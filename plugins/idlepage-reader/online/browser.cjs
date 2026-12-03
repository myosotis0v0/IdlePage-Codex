const {
  EdgeWindowControl, EdgeLifetime, BrowserWindowController, BrowserVisibility,
  openDedicatedEdge, openEdgeExtensions, setCompanionDirectory
} = require('./upstream.cjs');
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

class Browser {
  constructor(storage, directory, warn) {
    this.storage = storage;
    setCompanionDirectory(directory);
    this.control = new EdgeWindowControl();
    this.windows = new BrowserWindowController(this.control);
    this.lifetime = new EdgeLifetime(storage);
    this.attention = false;
    this.queue = Promise.resolve();
    this.visibility = new BrowserVisibility({windows:this.windows, canHide:() => !this.attention && !this.closed,
      onFailure:() => warn('hide-failed')});
  }
  serial(fn) {
    const pending = this.queue.then(fn);
    this.queue = pending.catch(() => {});
    return pending;
  }
  async ensure() {
    await this.lifetime.start();
    const s = await this.control.control('inspect');
    if (s.status === 'not-running') {
      await this.lifetime.launch(openDedicatedEdge);
      return true;
    }
    if (!['ok','no-window'].includes(s.status)) throw new Error('browser-failed');
    return s.visible > 0;
  }
  start() {
    return this.serial(async () => {
      if (this.closed) throw new Error('cancelled');
      if (await this.ensure()) await this.visibility.requestHide();
    });
  }
  login(show) {
    this.attention = show;
    return this.serial(async () => {
      if (this.closed || this.attention !== show) return;
      if (show) await this.reveal(false);
      else await this.visibility.requestHide();
    });
  }
  async reveal(manual) {
    for (let i = 0; i < 8; i++) {
      const result = await (manual ? this.windows.show() : this.windows.revealForAttention());
      if (result.status === 'ok') return;
      if (!['no-window','not-running'].includes(result.status)) break;
      await sleep(250);
    }
    throw new Error('show-failed');
  }
  action(kind) {
    return this.serial(async () => {
      if (this.closed) throw new Error('cancelled');
      if (kind === 'reset') {
        await this.lifetime.start();
        try { await this.lifetime.stop(); }
        finally { this.lifetime = new EdgeLifetime(this.storage); }
        if ((await this.control.control('inspect')).status !== 'not-running') throw new Error('browser-failed');
        this.windows.mode = 'managed'; this.attention = false;
      } else if (kind === 'hide') {
        const result = await this.windows.hide();
        if (!['ok','not-running'].includes(result.status)) throw new Error('hide-failed');
      } else {
        if (kind === 'setup') {
          await this.lifetime.launch(openEdgeExtensions);
        } else await this.ensure();
        await this.reveal(kind === 'show');
      }
    });
  }
  async close() {
    this.closed = true;
    this.visibility.dispose();
    await this.queue;
    await this.lifetime.stop();
  }
}
module.exports = { Browser };
