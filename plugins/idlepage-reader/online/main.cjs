// Only the owning WPF process controls this pipe. Browser HTTP is a separate, authenticated loopback API.
const { createInterface } = require('node:readline');
const { NovelService } = require('./service.cjs');
const send = value => process.stdout.write(JSON.stringify(value) + '\n');
const service = new NovelService(process.argv[2],process.argv[3],status => send({status}));
const lines = createInterface({input:process.stdin});
const ready = service.start();
lines.on('line', async line => {
  let msg;
  try {
    msg = JSON.parse(line);
    if (!Number.isSafeInteger(msg.id)) return;
    await ready;
    const result = await service.request(msg);
    send({id:msg.id,ok:true,...result});
  } catch (error) {
    const reason = /^[a-z][a-z-]{1,40}$/.test(error.message) ? error.message : 'service-failed';
    send({id:msg?.id,ok:false,reason});
  }
});
let stopping = false;
async function stop() {
  if (stopping) return;
  stopping = true;
  try { await ready; } catch {}
  try { await service.close(); } finally { process.exit(0); }
}
lines.once('close',stop);
process.stdout.on('error',stop);
ready.catch(() => {});
