const test = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs/promises');
const {join} = require('node:path');
const os = require('node:os');
const {setTimeout:delay} = require('node:timers/promises');
const {NovelService} = require('../plugins/idlepage-reader/online/service.cjs');
const {readCompanionOrigin} = require('../plugins/idlepage-reader/online/upstream.cjs');

test('paired companion protocol, login, cache, forced refresh, fallback, prefetch and cancellation', {timeout:20000}, async () => {
  const dir = await fs.mkdtemp(join(os.tmpdir(),'IdlePage-online-'));
  const events = [];
  const service = new NovelService(dir,null,s => events.push(s),() => ({
    start:async()=>{}, login:async show=>events.push(show?'reveal-login':'hide-login'),
    action:async op=>events.push(op),close:async()=>events.push('close')
  }));
  try {
    await service.start();
    const {endpoint,token} = JSON.parse(await fs.readFile(join(dir,'companion','pairing.json'),'utf8'));
    const origin = await readCompanionOrigin(join(__dirname,'../plugins/idlepage-reader/online'));
    const post = (route,body,auth=token) => fetch(endpoint+'/v1/'+route,{method:'POST',
      headers:{Origin:origin,Authorization:'Bearer '+auth,'Content-Type':'application/json'},body:JSON.stringify(body)});
    assert.equal((await post('tasks/next',{},'wrong')).status,401);
    async function next(kind) {
      for(let i=0;i<150;i++) {
        const {task}=await (await post('tasks/next',{})).json();
        if(task?.kind===kind) return task;
        await delay(15);
      }
      throw new Error('Missing task '+kind);
    }
    async function result(route,task,report) {
      assert.equal((await post(route+'/result',{taskId:task.id,report})).status,200);
    }
    async function observe(task,pageKind,extra={}) {
      await result('tasks',task,{state:'SiteContentVisible',pageKind,bodyCharacters:1200,bookLinks:2,
        verification:false,tooFrequent:false,captchaFrame:false,...extra});
    }
    const shelf = {books:[{id:'42',title:'样例',url:'https://www.qidian.com/book/42/'}],strategy:'table',
      anchorCount:1,truncated:false,pagination:'not-detected',containerHints:[]};
    let work = service.request({kind:'reset'});
    const first = await next('bookshelf-list');
    await observe(first,'login',{state:'NeedsLogin'});
    const login = await next('login');
    await delay(220);
    await observe(login,'bookshelf',{loginEvidence:'bookshelf-content'});
    const resumed = await next('bookshelf-list');
    assert.notEqual(first.id,resumed.id);
    assert.equal((await post('bookshelf/result',{taskId:first.id,report:shelf})).status,409);
    await observe(resumed,'bookshelf'); await result('bookshelf',resumed,shelf); await work;
    assert.deepEqual((await service.cache.shelf()).books,shelf.books);
    for (const event of ['reset','reveal-login','hide-login']) assert.ok(events.includes(event));
    const chapters=Array.from({length:6},(_,i)=>({id:String(i+1),title:'章节'+(i+1),volume:'第一卷',
      url:`https://www.qidian.com/chapter/42/${i+1}/`,payment:'unknown'}));
    work=service.request({kind:'catalog',book:'42'});
    const catalog=await next('catalog'); await observe(catalog,'book');
    await result('catalog',catalog,{bookId:'42',total:6,offset:0,chapters,declaredCount:6,truncated:false,strategy:'chapter-links'});
    await work;
    async function chapter(id,body,reason) {
      const task=await next('chapter'); assert.equal(task.url,chapters[id-1].url);
      await observe(task,'chapter');
      if(reason) await result('chapter',task,{status:'unavailable',reason});
      else {
        const firstHalf=body.slice(0,2);
        await result('chapter',task,{status:'available',total:body.length,offset:0,text:firstHalf});
        await result('chapter',task,{status:'available',total:body.length,offset:2,text:body.slice(2)});
      }
    }
    work=service.request({kind:'chapter',book:'42',chapter:'1'});
    await chapter(1,'','locked'); await chapter(2,'隔离测试正文');
    assert.deepEqual(await work,{chapter:'2',skipped:'章节1'});
    work=service.request({kind:'warm',book:'42',chapter:'2'});
    for(const id of [3,4,5]) await chapter(id,'缓存样例'+id);
    await work;
    assert.ok(await service.cache.chapter('42','5')); assert.equal(await service.cache.chapter('42','6'),undefined);
    await service.request({kind:'warm',book:'42',chapter:'5',count:0});
    assert.equal(await service.cache.chapter('42','6'),undefined);
    await assert.rejects(service.request({kind:'warm',book:'42',chapter:'5',count:21}),/invalid-count/);
    work=service.request({kind:'warm',book:'42',chapter:'5',count:1});
    await chapter(6,'单章预取'); await work;
    assert.equal((await service.cache.chapter('42','6')).text,'单章预取');
    work=service.request({kind:'refreshChapter',book:'42',chapter:'2'});
    await chapter(2,'强制刷新正文'); await work;
    assert.equal((await service.cache.chapter('42','2')).text,'强制刷新正文');
    const failed=assert.rejects(service.request({kind:'refreshChapter',book:'42',chapter:'2'}),/access-blocked/);
    const blocked=await next('chapter'); await observe(blocked,'chapter',{tooFrequent:true}); await failed;
    assert.equal((await service.cache.chapter('42','2')).text,'强制刷新正文');
    const cancelled=assert.rejects(service.request({kind:'shelf'}),/cancelled/);
    await next('bookshelf-list'); await service.request({kind:'cancel'}); await cancelled;
    for(const kind of ['show','hide','setup']) await service.request({kind});
    assert.deepEqual(events.slice(-3),['show','hide','setup']);
  } finally { await service.close(); await fs.rm(dir,{recursive:true,force:true}); }
  assert.equal(events.at(-1),'close');
});

test('reader pipe EOF shuts down the actual helper and releases its paired endpoint', {timeout:10000}, async () => {
  const {spawn} = require('node:child_process');
  const {once} = require('node:events');
  const root = join(__dirname,'../plugins/idlepage-reader/online');
  const dir = await fs.mkdtemp(join(os.tmpdir(),'IdlePage-pipe-'));
  const child = spawn(process.execPath,[join(root,'main.cjs'),dir,''],{stdio:['pipe','pipe','pipe'],windowsHide:true});
  const exit = once(child,'exit');
  try {
    const answer = once(child.stdout,'data');
    child.stdin.write(JSON.stringify({id:7,kind:'unknown'})+'\n');
    assert.equal(JSON.parse(String((await answer)[0])).reason,'unknown-command');
    const {endpoint} = JSON.parse(await fs.readFile(join(dir,'companion','pairing.json'),'utf8'));
    child.stdin.end();
    assert.equal((await exit)[0],0);
    await assert.rejects(fetch(endpoint+'/v1/status'));
  } finally { if (child.exitCode === null) child.kill(); await exit; await fs.rm(dir,{recursive:true,force:true}); }
});

test('dedicated profile guardian exits after its owner dies', {skip:process.platform !== 'win32',timeout:20000}, async () => {
  const {spawn} = require('node:child_process');
  const {once} = require('node:events');
  const dir = await fs.mkdtemp(join(os.tmpdir(),'IdlePage-watch-'));
  const upstream = require.resolve('../plugins/idlepage-reader/online/upstream.cjs');
  const script = "const { EdgeLifetime } = require(process.argv[1]); new EdgeLifetime(process.argv[2]).start().then(()=>process.exit(0)).catch(()=>process.exit(1))";
  try {
    // Brand-new profile with no Edge processes. Only the guardian is started.
    const child = spawn(process.execPath,['-e',script,upstream,dir],{env:{...process.env,LOCALAPPDATA:dir},windowsHide:true});
    assert.equal((await once(child,'exit'))[0],0);
    const runtime=join(dir,'browser-runtime',(await fs.readdir(join(dir,'browser-runtime')))[0]);
    for(let i=0;i<70;i++) {
      const status=await fs.readFile(join(runtime,'exit.json'),'utf8').catch(()=>null);
      if(status) { assert.equal(JSON.parse(status).status,'not-running'); return; }
      await delay(120);
    }
    assert.fail('Guardian did not finish after owner exit');
  } finally { await fs.rm(dir,{recursive:true,force:true}); }
});
