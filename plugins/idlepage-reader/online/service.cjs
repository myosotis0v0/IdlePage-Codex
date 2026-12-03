const { randomBytes, createHash } = require('node:crypto');
const { readFile, stat } = require('node:fs/promises');
const { join } = require('node:path');
const { setTimeout: delay } = require('node:timers/promises');
const { QidianAccessProbe, ReadingCache, LocalBridgeServer, prepareCompanion, readCompanionOrigin,
  readExistingPairingToken, parseCacheEntry } = require('./upstream.cjs');
const { Browser } = require('./browser.cjs');

class NovelService {
  constructor(storage, legacy, notify, makeBrowser = (...args) => new Browser(...args)) {
    this.storage = storage; this.legacy = legacy; this.notify = notify; this.makeBrowser = makeBrowser;
    this.probe = new QidianAccessProbe(); this.probe.invalidateTask();
    this.cache = new ReadingCache(join(storage,'reading-cache'));
    this.queue = Promise.resolve(); this.lastContact = 0;
  }
  async start() {
    await this.cache.initialize();
    const origin = await readCompanionOrigin(__dirname);
    const token = await readExistingPairingToken(this.storage) ?? randomBytes(32).toString('hex');
    this.bridge = new LocalBridgeServer({port:0, token, origin, probe:this.probe,
      onContact:() => { this.lastContact = Date.now(); }});
    await this.bridge.start();
    const {directory} = await prepareCompanion(__dirname,this.storage,this.bridge.endpoint(),token);
    this.browser = this.makeBrowser(this.storage,directory,reason => this.notify(reason));
  }
  async legacyEntry(key) {
    if (!this.legacy) return;
    const file = join(this.legacy,createHash('sha256').update(key).digest('hex') + '.json');
    try {
      if ((await stat(file)).size > 10 * 1024 * 1024) return;
      const entry = parseCacheEntry(JSON.parse(await readFile(file,'utf8')));
      if (entry?.key === key) return entry.value;
    } catch { /* Missing, concurrently evicted or invalid legacy data is a cache miss. */ }
  }
  async existingCatalog(book) {
    return (await this.cache.catalog(book) ?? await this.legacyEntry('catalog:' + book))?.catalog;
  }
  async cached(book,chapter) {
    return await this.cache.chapter(book,chapter) ?? await this.legacyEntry(`chapter:${book}:${chapter}`);
  }
  check(signal) { if (signal.aborted || this.closed) throw new Error('cancelled'); }
  async fetch(start, signal, background = false) {
    this.check(signal);
    this.probe.invalidateTask();
    start();
    try {
      await this.browser.start();
      let login = false;
      const started = Date.now();
      for (;;) {
        this.check(signal);
        this.probe.expireChapter();
        const snapshot = this.probe.snapshot();
        if (snapshot.report?.state === 'AccessBlocked' || snapshot.failure?.reason === 'access-blocked')
          throw new Error('access-blocked');
        if (snapshot.recovery.waitingLogin !== login) {
          login = snapshot.recovery.waitingLogin;
          if (background && login) throw new Error('needs-login');
          this.notify(login ? 'waiting-login' : 'loading');
          await this.browser.login(login);
        }
        if (!this.probe.currentTaskId()) {
          if (snapshot.failure || snapshot.chapterSummary?.status === 'unavailable')
            throw new Error(snapshot.failure?.reason ?? snapshot.chapterSummary.reason);
          if (this.browser.attention) await this.browser.login(false);
          return;
        }
        if (Date.now() - Math.max(this.lastContact,started) > 45000) throw new Error('connection-failed');
        await delay(160,undefined,{signal}).catch(() => { throw new Error('cancelled'); });
      }
    } finally {
      this.probe.invalidateTask();
    }
  }
  async shelf(signal) {
    await this.fetch(() => this.probe.startBookshelfExtraction(),signal);
    const shelf = this.probe.getBookshelf();
    if (!shelf || !await this.cache.saveShelf(shelf)) throw new Error('cache-error');
    return {};
  }
  async catalog(book,signal,force) {
    let value = !force && await this.existingCatalog(book);
    if (value) return value;
    await this.fetch(() => this.probe.resumeBook(book),signal);
    value = this.probe.getCatalog();
    if (!value || !value.total || value.chapters.length !== value.total || !await this.cache.saveCatalog(value))
      throw new Error('cache-error');
    return value;
  }
  async chapter(catalog, chapter, signal, force, background) {
    this.check(signal);
    if (!force && (await this.cached(catalog.bookId,chapter.id))?.url === chapter.url) return;
    await this.fetch(() => {
      const current = this.probe.getCatalog();
      if (current?.bookId !== catalog.bookId || !current.chapters.some(c => c.id === chapter.id && c.url === chapter.url))
        this.probe.resumeBook(catalog.bookId,catalog);
      if (!this.probe.selectChapter(catalog.bookId,chapter.id)) throw new Error('unknown-chapter');
    },signal,background);
    const result = this.probe.cacheChapter();
    if (result?.chapterId !== chapter.id || !await this.cache.saveChapter(result)) throw new Error('cache-error');
  }
  async run({kind,book,chapter,count = 3},signal) {
    this.check(signal);
    if (kind === 'warm') {
      if (!Number.isInteger(count) || count < 0 || count > 20) throw new Error('invalid-count');
      if (!count) return {};
    }
    if (kind === 'reset') { await this.browser.action('reset'); this.lastContact = 0; }
    if (kind === 'shelf' || kind === 'reset') return this.shelf(signal);
    if (!/^\d{1,20}$/.test(book ?? '')) throw new Error('unknown-book');
    const catalog = await this.catalog(book,signal,kind === 'catalog');
    if (kind === 'catalog') return {};
    const at = catalog.chapters.findIndex(c => c.id === chapter);
    if (at < 0) throw new Error('unknown-chapter');
    const warm = kind === 'warm';
    const end = warm ? Math.min(at+1+count,catalog.total) : at+1;
    let skipped;
    for (let i=warm ? at+1 : at; i<end; i++) {
      let c = catalog.chapters[i];
      try { await this.chapter(catalog,c,signal,kind === 'refreshChapter',warm); }
      catch (e) {
        // Only ordinary content failures can skip one chapter. Login and site blocks stop the task.
        if (kind === 'refreshChapter' || !['locked','unsupported-content','content-not-found','page-error'].includes(e.message) || !catalog.chapters[i+1]) throw e;
        skipped = c.title; c = catalog.chapters[++i];
        await this.chapter(catalog,c,signal,false,warm);
      }
      if (!warm) return {chapter:c.id,skipped};
    }
    return {skipped};
  }
  request(input) {
    if (this.closed) return Promise.reject(new Error('cancelled'));
    if (['show','hide','setup'].includes(input.kind)) return this.browser.action(input.kind);
    if (input.kind === 'cancel') { this.active?.abort(); return Promise.resolve({}); }
    if (!['reset','shelf','catalog','chapter','refreshChapter','warm'].includes(input.kind)) return Promise.reject(new Error('unknown-command'));
    this.active?.abort();
    const controller = new AbortController();
    this.active = controller;
    const task = this.queue.then(() => this.run(input,controller.signal));
    this.queue = task.catch(() => {});
    return task;
  }
  async close() {
    this.closed = true; this.active?.abort();
    await this.queue;
    try { await this.browser?.close(); } finally { await this.bridge?.close(); await this.cache.flush(); }
  }
}
module.exports = { NovelService };
