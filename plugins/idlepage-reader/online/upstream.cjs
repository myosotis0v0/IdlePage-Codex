var __create = Object.create;
var __defProp = Object.defineProperty;
var __getOwnPropDesc = Object.getOwnPropertyDescriptor;
var __getOwnPropNames = Object.getOwnPropertyNames;
var __getProtoOf = Object.getPrototypeOf;
var __hasOwnProp = Object.prototype.hasOwnProperty;
var __export = (target, all) => {
  for (var name in all)
    __defProp(target, name, { get: all[name], enumerable: true });
};
var __copyProps = (to, from, except, desc) => {
  if (from && typeof from === "object" || typeof from === "function") {
    for (let key of __getOwnPropNames(from))
      if (!__hasOwnProp.call(to, key) && key !== except)
        __defProp(to, key, { get: () => from[key], enumerable: !(desc = __getOwnPropDesc(from, key)) || desc.enumerable });
  }
  return to;
};
var __toESM = (mod, isNodeMode, target) => (target = mod != null ? __create(__getProtoOf(mod)) : {}, __copyProps(
  // If the importer is in node compatibility mode or this is not an ESM
  // file that has been converted to a CommonJS file using a Babel-
  // compatible transform (i.e. "__esModule" has not been set), then set
  // "default" to the CommonJS "module.exports" for node compatibility.
  isNodeMode || !mod || !mod.__esModule ? __defProp(target, "default", { value: mod, enumerable: true }) : target,
  mod
));
var __toCommonJS = (mod) => __copyProps(__defProp({}, "__esModule", { value: true }), mod);

// <stdin>
var stdin_exports = {};
__export(stdin_exports, {
  BrowserVisibility: () => BrowserVisibility,
  BrowserWindowController: () => BrowserWindowController,
  EdgeLifetime: () => EdgeLifetime,
  EdgeWindowControl: () => EdgeWindowControl,
  LocalBridgeServer: () => LocalBridgeServer,
  QidianAccessProbe: () => QidianAccessProbe,
  ReadingCache: () => ReadingCache,
  buildOrigin: () => buildOrigin,
  catalogStructure: () => catalogStructure,
  companionFiles: () => companionFiles,
  dedicatedEdgeArguments: () => dedicatedEdgeArguments,
  edgeWindowScript: () => edgeWindowScript,
  obsoleteCompanionFiles: () => obsoleteCompanionFiles,
  openDedicatedEdge: () => openDedicatedEdge,
  openEdgeExtensions: () => openEdgeExtensions,
  parseCacheEntry: () => parseCacheEntry,
  prepareCompanion: () => prepareCompanion,
  readCompanionOrigin: () => readCompanionOrigin,
  readExistingPairingToken: () => readExistingPairingToken,
  remotePattern: () => remotePattern,
  setCompanionDirectory: () => setCompanionDirectory
});
module.exports = __toCommonJS(stdin_exports);

// src/domain/bookshelf.ts
function parseBookshelfPage(value) {
  if (!value || typeof value !== "object" || Array.isArray(value)) return;
  const page = value;
  if (Object.keys(page).some((k) => !["books", "strategy", "anchorCount", "truncated", "pagination", "containerHints"].includes(k))) return;
  if (!["table", "known-container", "unconfirmed"].includes(page.strategy) || !["next-visible", "controls-visible", "not-detected"].includes(page.pagination) || typeof page.truncated !== "boolean" || !Number.isSafeInteger(page.anchorCount) || page.anchorCount < 0 || page.anchorCount > 1e4 || !Array.isArray(page.containerHints) || page.containerHints.length > 12 || !page.containerHints.every((x) => typeof x === "string" && /^[a-zA-Z0-9 .#_-]{1,120}$/.test(x)) || !Array.isArray(page.books) || page.books.length > 100) return;
  const books = [];
  const ids = /* @__PURE__ */ new Set();
  for (const value2 of page.books) {
    if (!value2 || typeof value2 !== "object" || Array.isArray(value2) || Object.keys(value2).some((k) => !["id", "title", "url"].includes(k))) return;
    const { id, title, url } = value2;
    if (typeof id !== "string" || !/^\d{1,20}$/.test(id) || ids.has(id) || typeof title !== "string" || !title.trim() || title.length > 120 || /[\u0000-\u001f]/.test(title) || typeof url !== "string") return;
    try {
      const parsed = new URL(url);
      if (parsed.protocol !== "https:" || !["www.qidian.com", "book.qidian.com"].includes(parsed.hostname) || parsed.port || parsed.username || parsed.password || parsed.search || parsed.hash || !new RegExp(`^/(?:book|info)/${id}/?$`).test(parsed.pathname)) return;
    } catch {
      return;
    }
    ids.add(id);
    books.push({ id, title: title.trim(), url: `https://www.qidian.com/book/${id}/` });
  }
  if (page.anchorCount < books.length) return;
  return {
    books,
    strategy: page.strategy,
    anchorCount: page.anchorCount,
    truncated: page.truncated,
    pagination: page.pagination,
    containerHints: [...page.containerHints]
  };
}

// src/domain/chapter.ts
var chapterFailureReasons = ["locked", "needs-login", "access-blocked", "page-error", "content-not-found", "unsupported-content", "timeout", "cancelled", "login-failed", "connection-failed"];
function parseChapterBatch(value) {
  if (!value || typeof value !== "object" || Array.isArray(value)) return;
  const r = value;
  if (r.status === "unavailable" && Object.keys(r).every((k) => ["status", "reason"].includes(k)) && chapterFailureReasons.includes(r.reason)) return r;
  if (r.status !== "available" || Object.keys(r).some((k) => !["status", "offset", "total", "text"].includes(k)) || !Number.isSafeInteger(r.offset) || r.offset < 0 || !Number.isSafeInteger(r.total) || r.total < 1 || r.total > 5e5 || typeof r.text !== "string" || !r.text.length || r.text.length > 2e3 || /[\u0000-\u0008\u000b\u000c\u000e-\u001f]/.test(r.text) || r.offset + r.text.length > r.total) return;
  return r;
}

// src/domain/catalog.ts
function parseCatalogBatch(value) {
  if (!value || typeof value !== "object" || Array.isArray(value)) return;
  const r = value;
  if (Object.keys(r).some((k) => !["bookId", "offset", "total", "declaredCount", "truncated", "strategy", "chapters"].includes(k)) || typeof r.bookId !== "string" || !/^\d{1,20}$/.test(r.bookId) || typeof r.truncated !== "boolean" || !["catalog-container", "chapter-links"].includes(r.strategy) || !["offset", "total"].every((k) => Number.isSafeInteger(r[k]) && r[k] >= 0 && r[k] <= 5e3) || !(r.declaredCount === null || Number.isSafeInteger(r.declaredCount) && r.declaredCount >= 0 && r.declaredCount <= 1e5) || !Array.isArray(r.chapters) || r.chapters.length > 10 || r.offset + r.chapters.length > r.total || r.total !== 0 && !r.chapters.length) return;
  const chapters = [];
  for (const value2 of r.chapters) {
    if (!value2 || typeof value2 !== "object" || Array.isArray(value2) || Object.keys(value2).some((k) => !["id", "title", "url", "volume", "payment"].includes(k))) return;
    const { id, title, url, volume, payment } = value2;
    if (typeof id !== "string" || !/^[a-zA-Z0-9_-]{1,80}$/.test(id) || typeof title !== "string" || !title.trim() || title.length > 160 || typeof volume !== "string" || volume.length > 80 || /[\u0000-\u001f]/.test(title + volume) || !["free", "paid", "unknown"].includes(payment) || typeof url !== "string" || url.length > 220) return;
    try {
      const u = new URL(url);
      if (u.protocol !== "https:" || u.username || u.password || u.port || u.search || u.hash) return;
      const modern = ["www.qidian.com", "vipreader.qidian.com"].includes(u.hostname) && new RegExp(`^/chapter/${r.bookId}/${id}/?$`).test(u.pathname) && /^\d+$/.test(id);
      const legacy = u.hostname === "read.qidian.com" && new RegExp(`^/chapter/[a-zA-Z0-9_-]{1,80}/${id}/?$`).test(u.pathname);
      if (!modern && !legacy) return;
    } catch {
      return;
    }
    chapters.push({ id, title: title.trim(), url, volume, payment });
  }
  return {
    bookId: r.bookId,
    offset: r.offset,
    total: r.total,
    declaredCount: r.declaredCount,
    truncated: r.truncated,
    strategy: r.strategy,
    chapters
  };
}

// src/application/QidianAccessProbe.ts
var import_node_crypto = require("node:crypto");

// src/domain/browserBridge.ts
function parseObservation(value) {
  if (!value || typeof value !== "object") return;
  const r = value;
  const keys = ["state", "pageKind", "bodyCharacters", "bookLinks", "verification", "tooFrequent", "captchaFrame", "loginEvidence"];
  if (Object.keys(r).some((key) => !keys.includes(key))) return;
  if (!["SiteContentVisible", "NeedsLogin", "AccessBlocked", "Indeterminate"].includes(r.state) || !["other", "login", "bookshelf", "book", "chapter"].includes(r.pageKind) || !["bodyCharacters", "bookLinks"].every((key) => typeof r[key] === "number" && Number.isSafeInteger(r[key]) && r[key] >= 0 && r[key] < 1e8) || !["verification", "tooFrequent", "captchaFrame"].every((key) => typeof r[key] === "boolean")) return;
  const result = { ...r };
  if (r.loginEvidence !== void 0 && (!["bookshelf-content", "signed-in-control"].includes(r.loginEvidence) || r.pageKind !== "bookshelf")) return;
  if (result.verification || result.tooFrequent || result.captchaFrame) result.state = "AccessBlocked";
  else if (result.pageKind === "login") result.state = "NeedsLogin";
  else if (result.loginEvidence && result.state !== "NeedsLogin") result.state = "SiteContentVisible";
  else if (result.state === "SiteContentVisible" && (result.bodyCharacters <= 500 || result.bookLinks === 0 && !["book", "chapter"].includes(result.pageKind))) result.state = "Indeterminate";
  return result;
}

// src/application/QidianAccessProbe.ts
var QidianAccessProbe = class {
  constructor(useCache = false) {
    this.useCache = useCache;
  }
  useCache;
  revision = 0;
  readingRevision = 0;
  background = false;
  readingMode = false;
  setReadingMode(enabled) {
    this.readingMode = enabled;
  }
  retryReadingChapter() {
    if (!this.taskCatalog?.chapters[this.pendingChapterIndex]) return false;
    this.cancelPrefetch();
    this.resetRecovery();
    this.background = false;
    this.beginChapter(this.pendingChapterIndex, this.taskCatalog);
    return true;
  }
  taskCatalog;
  prefetchResult;
  skippedChapter;
  skipNotice;
  takeSkipNotice() {
    const title = this.skipNotice;
    this.skipNotice = void 0;
    return title;
  }
  isPrefetching() {
    return this.background;
  }
  readingContext() {
    return this.readingChapter && this.readingCatalog ? { revision: this.readingRevision, catalog: this.readingCatalog, index: this.currentChapterIndex } : void 0;
  }
  takePrefetchResult() {
    const result = this.prefetchResult;
    this.prefetchResult = void 0;
    return result;
  }
  cancelPrefetch() {
    if (this.background) this.invalidateTask();
    this.prefetchResult = void 0;
  }
  startPrefetch(index) {
    if (this.task || !this.readingCatalog || index <= this.currentChapterIndex || index > this.currentChapterIndex + 3 || !this.readingCatalog.chapters[index]) return false;
    this.resetRecovery();
    this.background = true;
    this.beginChapter(index, this.readingCatalog);
    return true;
  }
  cacheTask;
  chapterSource = "online";
  suspended;
  recovered = false;
  taskStarted = Infinity;
  failure;
  failureSequence = 0;
  resetRecovery() {
    this.suspended = void 0;
    this.recovered = false;
    this.failure = void 0;
    this.taskStarted = Date.now();
  }
  waitForLogin() {
    if (this.background || this.readingMode && this.task?.kind === "chapter") {
      this.finishChapter({ status: "unavailable", reason: "needs-login" });
      return;
    }
    if (this.task?.kind === "login") return;
    if (this.recovered) {
      this.stop("login-failed");
      return;
    }
    this.suspended = this.task ?? void 0;
    this.task = this.createTask("login");
    this.taskStarted = Date.now();
    this.chapterDeadline = 0;
    this.chapterText = "";
    this.chapterTotal = 0;
    this.cacheTask = void 0;
    if (this.suspended?.kind === "catalog") this.catalog = void 0;
    this.phase = "waiting-login";
  }
  resumeAfterLogin() {
    if (!this.suspended) return;
    this.task = { ...this.suspended, id: (0, import_node_crypto.randomUUID)() };
    this.suspended = void 0;
    this.recovered = true;
    this.taskStarted = Date.now();
    this.report = void 0;
    this.phase = `waiting-${this.task.kind}`;
    if (this.task.kind === "chapter") this.chapterDeadline = Date.now() + 9e4;
  }
  cancel() {
    if (!this.task) return false;
    this.stop("cancelled");
    return true;
  }
  failConnection(taskId) {
    if (!this.isCurrentTask(taskId)) return false;
    this.stop("connection-failed");
    return true;
  }
  stop(reason) {
    const chapter = this.task?.kind === "chapter" || this.suspended?.kind === "chapter";
    this.failure = { reason, sequence: ++this.failureSequence };
    this.suspended = void 0;
    if (chapter) this.finishChapter({ status: "unavailable", reason });
    else {
      this.task = null;
      this.chapterDeadline = 0;
      this.phase = "task-failed";
    }
    if (reason === "cancelled") {
      this.phase = "cancelled";
      this.report = void 0;
    }
  }
  cacheRevision() {
    return this.revision;
  }
  invalidateTask() {
    this.background = false;
    this.prefetchResult = void 0;
    this.skippedChapter = void 0;
    this.skipNotice = void 0;
    this.task = null;
    this.suspended = void 0;
    this.failure = void 0;
    this.report = void 0;
    this.chapterDeadline = 0;
    this.chapterText = "";
    this.cacheTask = void 0;
    this.chapter = void 0;
    this.chapterGoal = false;
    this.phase = "idle";
  }
  readingLocation() {
    return { bookId: this.readingCatalog?.bookId, chapterId: this.readingCatalog?.chapters[this.currentChapterIndex]?.id };
  }
  bookSelectionRevision = 0;
  selectBook(bookId, cached) {
    if (!this.bookshelf?.books.some((book) => book.id === bookId)) return false;
    return this.resumeBook(bookId, cached);
  }
  /** Resume a validated local bookmark even when its shelf page was evicted. */
  resumeBook(bookId, cached) {
    if (!/^\d{1,20}$/.test(bookId)) return false;
    this.bookSelectionRevision++;
    this.resetRecovery();
    this.chapterGoal = false;
    this.catalogGoal = false;
    this.chapter = void 0;
    this.chapterText = "";
    this.chapterDeadline = 0;
    this.report = void 0;
    if (cached?.bookId === bookId && cached.chapters.length === cached.total && cached.total > 0) {
      this.catalog = structuredClone(cached);
      this.task = null;
      this.phase = "catalog-preview-ready";
    } else this.beginCatalog(bookId);
    return true;
  }
  selectChapter(bookId, chapterId) {
    if (this.catalog?.bookId !== bookId || this.catalog.chapters.length !== this.catalog.total) return false;
    const index = this.catalog.chapters.findIndex((chapter) => chapter.id === chapterId);
    if (index < 0) return false;
    this.resetRecovery();
    this.chapterGoal = true;
    this.chapter = void 0;
    this.beginChapter(index);
    return true;
  }
  restoreMetadata(shelf, catalog) {
    this.bookshelf = shelf;
    if (catalog?.bookId === shelf?.books[0]?.id) this.catalog = catalog;
  }
  pendingCacheChapter() {
    if (!this.cacheTask || this.cacheTask !== this.task?.id || !this.taskCatalog) return;
    return { taskId: this.cacheTask, bookId: this.taskCatalog.bookId, ...this.taskCatalog.chapters[this.pendingChapterIndex] };
  }
  resolveCachedChapter(taskId, cached) {
    const pending = this.pendingCacheChapter();
    if (!pending || pending.taskId !== taskId) return false;
    this.cacheTask = void 0;
    if (cached && cached.bookId === pending.bookId && cached.chapterId === pending.id && cached.url === pending.url) {
      this.finishChapter({ status: "available", title: pending.title, text: cached.text }, "cache");
    } else {
      this.phase = "waiting-chapter";
      this.chapterDeadline = Date.now() + 9e4;
    }
    return true;
  }
  cacheChapter() {
    const chapter = this.readingCatalog?.chapters[this.currentChapterIndex];
    if (!chapter || !this.readingChapter || this.chapterSource !== "online") return;
    return { bookId: this.readingCatalog.bookId, chapterId: chapter.id, url: chapter.url, title: chapter.title, text: this.readingChapter.text };
  }
  task = this.createTask("access");
  report;
  bookshelf;
  catalog;
  catalogGoal = false;
  chapterGoal = false;
  chapter;
  readingChapter;
  readingCatalog;
  currentChapterIndex = -1;
  pendingChapterIndex = 0;
  chapterText = "";
  chapterTotal = 0;
  chapterTitle = "";
  chapterDeadline = 0;
  chapterDiagnostics;
  phase = "waiting-access";
  lastSeenAt;
  observedTaskId;
  hasObservedTask(taskId) {
    return this.observedTaskId === taskId;
  }
  isCurrentTask(taskId) {
    return this.task?.id === taskId;
  }
  currentTaskId() {
    return this.task?.id;
  }
  createTask(kind) {
    return { id: (0, import_node_crypto.randomUUID)(), kind, url: kind === "access" ? "https://www.qidian.com/" : "https://my.qidian.com/bookcase/" };
  }
  nextTask() {
    if (this.task && !Number.isFinite(this.taskStarted)) this.taskStarted = Date.now();
    this.expireChapter();
    this.lastSeenAt = (/* @__PURE__ */ new Date()).toISOString();
    return this.task && !this.pendingCacheChapter() ? { ...this.task } : null;
  }
  accept(taskId, value) {
    this.expireChapter();
    if (!this.task || taskId !== this.task.id) return "stale";
    const observation = parseObservation(value);
    if (!observation) return "invalid";
    this.observedTaskId = this.task.id;
    this.lastSeenAt = (/* @__PURE__ */ new Date()).toISOString();
    this.report = { ...observation, taskKind: this.task.kind, observedAt: this.lastSeenAt };
    if (observation.state === "AccessBlocked") {
      if (observation.pageKind === "login" && !observation.tooFrequent) this.waitForLogin();
      else this.stop("access-blocked");
      return "accepted";
    }
    if (observation.state === "NeedsLogin") {
      this.waitForLogin();
      return "accepted";
    }
    if (this.task.kind === "login") {
      if (observation.state === "SiteContentVisible" && observation.pageKind === "bookshelf" && observation.loginEvidence) this.resumeAfterLogin();
      return "accepted";
    }
    if (observation.state === "SiteContentVisible") {
      if (this.task.kind === "access") {
        this.task = this.createTask("bookshelf");
        this.taskStarted = Date.now();
        this.phase = "waiting-bookshelf";
      } else if (this.task.kind === "bookshelf" && observation.pageKind === "bookshelf") {
        this.task = null;
        this.phase = "probe-complete";
      }
    }
    return "accepted";
  }
  startBookshelfExtraction(forCatalog = false) {
    this.resetRecovery();
    if (!forCatalog) this.chapterGoal = false;
    this.chapterDeadline = 0;
    this.chapter = void 0;
    this.chapterText = "";
    this.catalogGoal = forCatalog;
    this.catalog = void 0;
    this.task = this.createTask("bookshelf-list");
    this.report = void 0;
    this.bookshelf = void 0;
    this.phase = "waiting-bookshelf-list";
  }
  acceptBookshelf(taskId, value) {
    this.expireChapter();
    if (!this.task || this.task.kind !== "bookshelf-list" || taskId !== this.task.id) return "stale";
    if (this.report?.state !== "SiteContentVisible" || this.report.pageKind !== "bookshelf") return "invalid";
    const page = parseBookshelfPage(value);
    if (!page || !page.books.length && page.strategy === "unconfirmed") return "invalid";
    this.bookshelf = page;
    this.revision++;
    this.task = null;
    this.lastSeenAt = (/* @__PURE__ */ new Date()).toISOString();
    this.phase = page.strategy === "unconfirmed" ? "bookshelf-candidates-ready" : "bookshelf-page-ready";
    if (this.catalogGoal && page.strategy !== "unconfirmed" && page.books[0]) this.beginCatalog(page.books[0].id);
    return "accepted";
  }
  beginCatalog(bookId) {
    this.taskStarted = Date.now();
    this.task = { id: (0, import_node_crypto.randomUUID)(), kind: "catalog", bookId, url: `https://www.qidian.com/book/${bookId}/#Catalog` };
    this.report = void 0;
    this.catalog = void 0;
    this.phase = "waiting-catalog";
  }
  startCatalogExtraction(forChapter = false) {
    this.resetRecovery();
    if (!forChapter) this.chapterGoal = false;
    this.chapterDeadline = 0;
    this.chapter = void 0;
    this.chapterText = "";
    this.catalogGoal = true;
    if (this.bookshelf?.strategy !== "unconfirmed" && this.bookshelf?.books[0]) this.beginCatalog(this.bookshelf.books[0].id);
    else this.startBookshelfExtraction(true);
  }
  startChapterExtraction() {
    this.resetRecovery();
    this.chapterGoal = true;
    this.chapter = void 0;
    this.chapterText = "";
    this.chapterTotal = 0;
    if (this.catalog?.chapters.length === this.catalog?.total && this.catalog?.chapters[0]) this.beginChapter();
    else this.startCatalogExtraction(true);
  }
  startNextChapter() {
    this.cancelPrefetch();
    if (this.task) return "busy";
    if (!this.readingChapter || this.currentChapterIndex < 0 || !this.readingCatalog) return "not-ready";
    this.catalog = this.readingCatalog;
    const next = this.currentChapterIndex + 1;
    if (next >= this.catalog.chapters.length) return "end";
    this.resetRecovery();
    this.chapter = void 0;
    this.beginChapter(next);
    return "started";
  }
  getReadingChapter() {
    return this.readingChapter ? structuredClone(this.readingChapter) : void 0;
  }
  beginChapter(index = 0, catalog = this.catalog, fallback = false) {
    if (!fallback) this.skippedChapter = void 0;
    this.taskCatalog = catalog;
    this.taskStarted = Date.now();
    this.pendingChapterIndex = index;
    this.chapterDiagnostics = void 0;
    const chapter = catalog.chapters[index];
    this.chapterTitle = chapter.title;
    this.chapterText = "";
    this.chapterTotal = 0;
    this.chapterDeadline = Date.now() + 9e4;
    this.task = {
      id: (0, import_node_crypto.randomUUID)(),
      kind: "chapter",
      bookId: catalog.bookId,
      url: chapter.url,
      ...this.background ? { purpose: "prefetch" } : this.readingMode ? { purpose: "reading" } : {}
    };
    this.report = void 0;
    this.phase = "waiting-chapter";
    this.cacheTask = this.useCache ? this.task.id : void 0;
    if (this.cacheTask) {
      this.phase = "checking-cache";
      this.chapterDeadline = 0;
    }
  }
  finishChapter(result, source = "online") {
    if (result.status === "unavailable" && result.reason !== "cancelled" && (this.readingMode || this.background) && !this.skippedChapter && this.taskCatalog?.chapters[this.pendingChapterIndex + 1]) {
      this.skippedChapter = { index: this.pendingChapterIndex, title: this.taskCatalog.chapters[this.pendingChapterIndex].title };
      this.failure = void 0;
      this.beginChapter(this.pendingChapterIndex + 1, this.taskCatalog, true);
      return;
    }
    if (result.status === "available" && this.skippedChapter) this.skipNotice = this.skippedChapter.title;
    if (this.background) {
      const target = this.taskCatalog.chapters[this.pendingChapterIndex];
      this.prefetchResult = result.status === "available" ? { skippedIndex: this.skippedChapter?.index, chapter: { bookId: this.taskCatalog.bookId, chapterId: target.id, url: target.url, title: target.title, text: result.text } } : { reason: result.reason };
      this.background = false;
      this.task = null;
      this.chapterText = "";
      this.chapterDeadline = 0;
      this.cacheTask = void 0;
      this.phase = result.status === "available" ? "prefetch-ready" : "prefetch-failed";
      return;
    }
    if (result.status === "available") {
      this.readingRevision++;
      this.chapterSource = source;
      this.readingChapter = result;
      this.readingCatalog = this.taskCatalog;
      this.currentChapterIndex = this.pendingChapterIndex;
      this.revision++;
    }
    this.chapter = result;
    this.task = null;
    this.chapterGoal = false;
    this.chapterText = "";
    this.chapterDeadline = 0;
    this.phase = result.status === "available" ? "chapter-preview-ready" : "chapter-unavailable";
  }
  expireChapter(now = Date.now()) {
    if (!this.task || this.pendingCacheChapter()) return false;
    const deadline = this.task.kind === "chapter" ? this.chapterDeadline : this.taskStarted + (this.task.kind === "login" ? 10 * 6e4 : 9e4);
    if (!deadline || now < deadline) return false;
    this.stop("timeout");
    return true;
  }
  acceptChapter(taskId, value) {
    this.expireChapter();
    if (!this.task || this.task.kind !== "chapter" || taskId !== this.task.id) return "stale";
    const batch = parseChapterBatch(value);
    if (!batch) return "invalid";
    if (batch.status === "unavailable") {
      if (batch.reason === "needs-login") this.waitForLogin();
      else this.finishChapter(batch);
      return "accepted";
    }
    if (this.report?.state !== "SiteContentVisible" || this.report.pageKind !== "chapter") return "invalid";
    if (this.chapterTotal && batch.total !== this.chapterTotal) return "invalid";
    if (batch.offset < this.chapterText.length) return this.chapterText.slice(batch.offset, batch.offset + batch.text.length) === batch.text ? "accepted" : "invalid";
    if (batch.offset !== this.chapterText.length) return "invalid";
    this.chapterTotal = batch.total;
    this.chapterText += batch.text;
    this.phase = "receiving-chapter";
    if (this.chapterText.length === batch.total) this.finishChapter({ status: "available", title: this.chapterTitle, text: this.chapterText });
    return "accepted";
  }
  getChapter() {
    return this.chapter ? structuredClone(this.chapter) : void 0;
  }
  acceptChapterDiagnostics(taskId, value) {
    if (!this.task || this.task.kind !== "chapter" || this.task.id !== taskId) return "stale";
    if (!value || typeof value !== "object" || Array.isArray(value)) return "invalid";
    const r = value;
    const labels = (value2) => Array.isArray(value2) && value2.length <= 12 && value2.every((c) => typeof c === "string" && c.length <= 180 && /^[a-z][a-z0-9]*(?:[.#][a-zA-Z][a-zA-Z_-]{0,39})*$/.test(c));
    if (Object.keys(r).some((k) => !["paragraphs", "containers", "annotationNodes"].includes(k)) || !Number.isSafeInteger(r.paragraphs) || r.paragraphs < 0 || r.paragraphs > 1e4 || !labels(r.containers) || r.annotationNodes !== void 0 && !labels(r.annotationNodes)) return "invalid";
    this.chapterDiagnostics = { paragraphs: r.paragraphs, containers: [...r.containers], ...r.annotationNodes ? { annotationNodes: r.annotationNodes } : {} };
    return "accepted";
  }
  acceptCatalog(taskId, value) {
    this.expireChapter();
    if (!this.task || this.task.kind !== "catalog" || this.task.id !== taskId) return "stale";
    if (this.report?.state !== "SiteContentVisible" || this.report.pageKind !== "book") return "invalid";
    const batch = parseCatalogBatch(value);
    if (!batch || batch.bookId !== this.task.bookId) return "invalid";
    if (!batch.total) {
      this.phase = "catalog-not-ready";
      return "accepted";
    }
    if (!this.catalog) {
      if (batch.offset !== 0) return "invalid";
      const { offset: _, ...meta } = batch;
      this.catalog = { ...meta, chapters: [] };
    }
    const catalog = this.catalog;
    if (catalog.total !== batch.total || catalog.strategy !== batch.strategy || catalog.declaredCount !== batch.declaredCount || catalog.truncated !== batch.truncated) return "invalid";
    if (batch.offset < catalog.chapters.length) {
      return JSON.stringify(catalog.chapters.slice(batch.offset, batch.offset + batch.chapters.length)) === JSON.stringify(batch.chapters) ? "accepted" : "invalid";
    }
    if (batch.offset !== catalog.chapters.length) return "invalid";
    const ids = new Set(catalog.chapters.map((c) => c.id));
    for (const chapter of batch.chapters) {
      if (ids.has(chapter.id)) return "invalid";
      ids.add(chapter.id);
    }
    catalog.chapters.push(...batch.chapters);
    this.lastSeenAt = (/* @__PURE__ */ new Date()).toISOString();
    this.phase = "receiving-catalog";
    if (catalog.chapters.length === catalog.total) {
      this.revision++;
      this.task = null;
      this.phase = "catalog-preview-ready";
      if (this.chapterGoal) this.beginChapter();
    }
    return "accepted";
  }
  getCatalog() {
    return this.catalog ? structuredClone(this.catalog) : void 0;
  }
  getBookshelf() {
    return this.bookshelf ? structuredClone(this.bookshelf) : void 0;
  }
  snapshot() {
    return {
      phase: this.phase,
      background: this.background,
      bookSelectionRevision: this.bookSelectionRevision,
      recovery: { waitingLogin: !!this.suspended, resumed: this.recovered },
      failure: this.failure,
      chapterSource: this.chapterSource,
      lastSeenAt: this.lastSeenAt,
      report: this.report ? { ...this.report } : void 0,
      chapterNavigation: { current: this.currentChapterIndex + 1, total: (this.readingCatalog ?? this.catalog)?.chapters.length ?? 0, busy: !!this.task && !this.background, canNext: (!this.task || this.background) && !!this.readingChapter && this.currentChapterIndex + 1 < (this.readingCatalog?.chapters.length ?? 0) },
      chapterSummary: this.chapter ? this.chapter.status === "available" ? { status: "available", characters: this.chapter.text.length } : { ...this.chapter } : void 0,
      chapterDiagnostics: this.chapterDiagnostics,
      catalogSummary: this.catalog ? { count: this.catalog.chapters.length, total: this.catalog.total, declaredCount: this.catalog.declaredCount, truncated: this.catalog.truncated, strategy: this.catalog.strategy, free: this.catalog.chapters.filter((c) => c.payment === "free").length, paid: this.catalog.chapters.filter((c) => c.payment === "paid").length, unknown: this.catalog.chapters.filter((c) => c.payment === "unknown").length } : void 0,
      bookshelfSummary: this.bookshelf ? { count: this.bookshelf.books.length, truncated: this.bookshelf.truncated, strategy: this.bookshelf.strategy, pagination: this.bookshelf.pagination, containerHints: [...this.bookshelf.containerHints] } : void 0
    };
  }
  restart() {
    this.resetRecovery();
    this.chapterGoal = false;
    this.chapter = void 0;
    this.chapterText = "";
    this.chapterDeadline = 0;
    this.task = this.createTask("access");
    this.report = void 0;
    this.bookshelf = void 0;
    this.catalog = void 0;
    this.catalogGoal = false;
    this.phase = "waiting-access";
  }
};

// src/application/BrowserVisibility.ts
var BrowserVisibility = class {
  constructor(options) {
    this.options = options;
  }
  options;
  pending;
  disposed = false;
  lastResult;
  dispose() {
    this.disposed = true;
  }
  requestHide() {
    if (this.pending) return this.pending;
    const result = this.hide();
    this.pending = result;
    void result.finally(() => {
      if (this.pending === result) this.pending = void 0;
    });
    return result;
  }
  async hide() {
    for (let attempt = 0; attempt < (this.options.attempts ?? 6); attempt++) {
      if (this.disposed || !this.options.canHide()) return;
      try {
        const result = await this.options.windows.hideAutomatically();
        if (!result) return;
        this.lastResult = result;
        if (result.status === "ok") return;
        if (!["not-running", "no-window"].includes(result.status)) break;
      } catch {
        break;
      }
      await new Promise((resolve3) => setTimeout(resolve3, this.options.delayMs ?? 250));
    }
    if (!this.disposed && this.options.canHide() && this.options.windows.mode === "managed") this.options.onFailure?.();
  }
};

// src/application/BrowserWindowController.ts
var BrowserWindowController = class {
  constructor(port) {
    this.port = port;
  }
  port;
  mode = "managed";
  queue = Promise.resolve();
  show() {
    return this.schedule(async () => {
      const result = await this.port.control("show");
      if (result.status === "ok") this.mode = "diagnostic";
      return result;
    });
  }
  hide() {
    return this.schedule(async () => {
      const result = await this.port.control("hide");
      if (result.status === "ok") this.mode = "managed";
      return result;
    });
  }
  hideAutomatically() {
    return this.schedule(() => this.mode === "diagnostic" ? Promise.resolve(void 0) : this.port.control("hide"));
  }
  // Login visibility is temporary, rather than an explicit diagnostic override.
  revealForAttention() {
    return this.schedule(() => this.port.control("show"));
  }
  schedule(operation) {
    const result = this.queue.then(operation);
    this.queue = result.catch(() => {
    });
    return result;
  }
};

// src/infrastructure/cache/ReadingCache.ts
var import_node_crypto2 = require("node:crypto");
var import_promises = require("node:fs/promises");
var import_node_path = require("node:path");

// src/domain/readingCache.ts
function catalogStructure(catalog) {
  const volumes = [];
  for (const chapter of catalog.chapters) {
    if (volumes.at(-1)?.title !== chapter.volume) volumes.push({ id: `${catalog.bookId}:volume:${volumes.length}`, title: chapter.volume, chapterIds: [] });
    volumes.at(-1).chapterIds.push(chapter.id);
  }
  return { catalog: structuredClone(catalog), volumes };
}
function parseCacheEntry(value) {
  if (!value || typeof value !== "object") return;
  const entry = value;
  if (entry.version !== 1 || typeof entry.key !== "string" || Object.keys(entry).some((k) => !["version", "key", "kind", "value"].includes(k))) return;
  if (entry.kind === "shelf" && entry.key === "shelf:qidian") {
    const shelf = parseBookshelfPage(entry.value);
    if (shelf) return { version: 1, key: entry.key, kind: "shelf", value: shelf };
  }
  if (entry.kind === "catalog") {
    const catalog = entry.value?.catalog;
    if (!catalog || !Array.isArray(catalog.chapters) || catalog.chapters.length !== catalog.total || catalog.total > 5e3 || entry.key !== `catalog:${catalog.bookId}` || !catalog.total || Object.keys(catalog).some((k) => !["bookId", "total", "declaredCount", "truncated", "strategy", "chapters"].includes(k))) return;
    const ids = /* @__PURE__ */ new Set();
    for (let offset = 0; offset < catalog.total; offset += 10) {
      const batch = parseCatalogBatch({ ...catalog, offset, chapters: catalog.chapters.slice(offset, offset + 10) });
      if (!batch) return;
      for (const chapter of batch.chapters) {
        if (ids.has(chapter.id)) return;
        ids.add(chapter.id);
      }
    }
    const structure = catalogStructure(catalog);
    if (JSON.stringify(entry.value.volumes) !== JSON.stringify(structure.volumes)) return;
    return { version: 1, key: entry.key, kind: "catalog", value: structure };
  }
  if (entry.kind === "chapter") {
    const chapter = entry.value;
    if (!chapter || Object.keys(chapter).some((k) => !["bookId", "chapterId", "url", "title", "text"].includes(k)) || typeof chapter.text !== "string" || !chapter.text.trim() || chapter.text.length > 5e5 || typeof chapter.title !== "string" || !chapter.title.trim() || chapter.title.length > 160 || entry.key !== `chapter:${chapter.bookId}:${chapter.chapterId}`) return;
    const mapping = parseCatalogBatch({
      bookId: chapter.bookId,
      offset: 0,
      total: 1,
      declaredCount: null,
      truncated: false,
      strategy: "chapter-links",
      chapters: [{ id: chapter.chapterId, title: chapter.title, url: chapter.url, volume: "", payment: "unknown" }]
    });
    if (mapping) return { version: 1, key: entry.key, kind: "chapter", value: { ...chapter } };
  }
}

// src/infrastructure/cache/ReadingCache.ts
var digest = (key) => (0, import_node_crypto2.createHash)("sha256").update(key).digest("hex");
var ReadingCache = class {
  constructor(directory, limitBytes = 200 * 1024 * 1024) {
    this.limitBytes = limitBytes;
    if (!Number.isSafeInteger(limitBytes) || limitBytes < 1024) throw new Error("InvalidCacheLimit");
    this.directory = (0, import_node_path.resolve)(directory);
  }
  limitBytes;
  records = /* @__PURE__ */ new Map();
  queue = Promise.resolve();
  clock = Date.now();
  directory;
  initialize() {
    return this.serial(async () => {
      await (0, import_promises.mkdir)(this.directory, { recursive: true });
      this.records.clear();
      for (const name of await (0, import_promises.readdir)(this.directory)) {
        if (/^[a-f0-9]{64}\.json\.tmp-[a-f0-9-]+$/.test(name)) {
          await (0, import_promises.unlink)((0, import_node_path.join)(this.directory, name));
          continue;
        }
        if (!/^[a-f0-9]{64}\.json$/.test(name)) continue;
        try {
          const info = await (0, import_promises.stat)((0, import_node_path.join)(this.directory, name));
          if (!info.isFile() || info.size > 10 * 1024 * 1024) throw new Error("CacheOversized");
          const entry = parseCacheEntry(JSON.parse(await (0, import_promises.readFile)((0, import_node_path.join)(this.directory, name), "utf8")));
          if (!entry || name !== digest(entry.key) + ".json") throw new Error("CacheInvalid");
          this.records.set(digest(entry.key), { key: entry.key, kind: entry.kind, bytes: info.size, touched: info.mtimeMs });
        } catch {
          await (0, import_promises.unlink)((0, import_node_path.join)(this.directory, name));
        }
      }
      this.clock = Math.max(this.clock, ...[...this.records.values()].map((r) => r.touched));
      await this.trim();
      await this.writeIndex();
    });
  }
  setLimit(bytes) {
    return this.serial(async () => {
      if (!Number.isSafeInteger(bytes) || bytes < 1024) throw new Error("InvalidCacheLimit");
      this.limitBytes = bytes;
      await this.trim();
      await this.writeIndex();
    });
  }
  saveShelf(value) {
    return this.put({ version: 1, key: "shelf:qidian", kind: "shelf", value });
  }
  saveCatalog(value) {
    return this.put({ version: 1, key: `catalog:${value.bookId}`, kind: "catalog", value: catalogStructure(value) });
  }
  saveChapter(value) {
    return this.put({ version: 1, key: `chapter:${value.bookId}:${value.chapterId}`, kind: "chapter", value });
  }
  async shelf() {
    const e = await this.get("shelf:qidian");
    return e?.kind === "shelf" ? e.value : void 0;
  }
  async catalog(bookId) {
    const e = await this.get(`catalog:${bookId}`);
    return e?.kind === "catalog" ? e.value : void 0;
  }
  async chapter(bookId, chapterId) {
    const e = await this.get(`chapter:${bookId}:${chapterId}`);
    return e?.kind === "chapter" ? e.value : void 0;
  }
  summary() {
    return { entries: this.records.size, bytes: this.size(), limitBytes: this.limitBytes };
  }
  flush() {
    return this.queue;
  }
  get(key) {
    return this.serial(async () => {
      const hash = digest(key);
      const record = this.records.get(hash);
      if (!record) return;
      let value;
      try {
        const info = await (0, import_promises.stat)((0, import_node_path.join)(this.directory, hash + ".json"));
        if (info.size > 10 * 1024 * 1024) throw new Error("CacheOversized");
        value = parseCacheEntry(JSON.parse(await (0, import_promises.readFile)((0, import_node_path.join)(this.directory, hash + ".json"), "utf8")));
        if (!value || value.key !== key) throw new Error("CacheInvalid");
      } catch {
        await (0, import_promises.unlink)((0, import_node_path.join)(this.directory, hash + ".json")).catch((error) => {
          if (error.code !== "ENOENT") throw error;
        });
        this.records.delete(hash);
        await this.writeIndex();
        return;
      }
      record.touched = ++this.clock;
      const { utimes } = await import("node:fs/promises");
      await utimes((0, import_node_path.join)(this.directory, hash + ".json"), new Date(record.touched), new Date(record.touched));
      await this.writeIndex();
      return value;
    });
  }
  put(value) {
    return this.serial(async () => {
      const entry = parseCacheEntry(value);
      if (!entry) throw new Error("InvalidCacheData");
      const body = JSON.stringify(entry);
      const bytes = Buffer.byteLength(body);
      if (bytes + 1024 > this.limitBytes) return false;
      const hash = digest(entry.key);
      const temporary = (0, import_node_path.join)(this.directory, hash + ".json.tmp-" + (0, import_node_crypto2.randomUUID)());
      await (0, import_promises.writeFile)(temporary, body, { encoding: "utf8", mode: 384 });
      await (0, import_promises.rename)(temporary, (0, import_node_path.join)(this.directory, hash + ".json"));
      this.records.set(hash, { key: entry.key, kind: entry.kind, bytes, touched: ++this.clock });
      await this.trim(hash);
      await this.writeIndex();
      return this.records.has(hash);
    });
  }
  indexBody() {
    return JSON.stringify({ version: 1, entries: Object.fromEntries(this.records) });
  }
  size() {
    return [...this.records.values()].reduce((sum, entry) => sum + entry.bytes, Buffer.byteLength(this.indexBody()));
  }
  async trim(keep) {
    while (this.size() > this.limitBytes && this.records.size) {
      const candidate = [...this.records.entries()].filter(([hash]) => hash !== keep).sort((a, b) => Number(a[1].kind !== "chapter") - Number(b[1].kind !== "chapter") || a[1].touched - b[1].touched)[0];
      const victim = candidate ?? [...this.records.entries()][0];
      await (0, import_promises.unlink)((0, import_node_path.join)(this.directory, victim[0] + ".json"));
      this.records.delete(victim[0]);
    }
  }
  async writeIndex() {
    const temporary = (0, import_node_path.join)(this.directory, "index.tmp");
    await (0, import_promises.writeFile)(temporary, this.indexBody(), { encoding: "utf8", mode: 384 });
    await (0, import_promises.rename)(temporary, (0, import_node_path.join)(this.directory, "index.json"));
  }
  serial(operation) {
    const result = this.queue.then(operation);
    this.queue = result.catch(() => {
    });
    return result;
  }
};

// src/infrastructure/local-bridge/LocalBridgeServer.ts
var import_node_http = require("node:http");
var import_node_crypto3 = require("node:crypto");
var LocalBridgeServer = class {
  constructor(options) {
    this.options = options;
    if (!/^[a-f0-9]{64}$/.test(options.token) || !/^chrome-extension:\/\/[a-p]{32}$/.test(options.origin)) throw new Error("InvalidBridgeConfiguration");
  }
  options;
  server;
  actualPort = 0;
  async start() {
    if (this.server) throw new Error("BridgeAlreadyStarted");
    const server = (0, import_node_http.createServer)((req, res) => {
      void this.handle(req, res).catch(() => {
        if (!res.headersSent) this.reply(res, 500, { error: "InternalError" });
        else res.destroy();
      });
    });
    server.requestTimeout = 1e4;
    server.headersTimeout = 1e4;
    server.maxHeadersCount = 32;
    server.maxConnections = 16;
    this.server = server;
    try {
      await new Promise((resolve3, reject) => {
        server.once("error", reject);
        server.listen(this.options.port, "127.0.0.1", () => {
          server.removeListener("error", reject);
          resolve3();
        });
      });
      const address = server.address();
      if (!address || typeof address === "string") throw new Error("InvalidBridgeAddress");
      this.actualPort = address.port;
    } catch (error) {
      this.server = void 0;
      throw error;
    }
  }
  endpoint() {
    return `http://127.0.0.1:${this.actualPort}`;
  }
  async close() {
    const server = this.server;
    this.server = void 0;
    if (!server) return;
    await new Promise((resolve3, reject) => {
      server.close((error) => error ? reject(error) : resolve3());
      server.closeAllConnections();
    });
  }
  async readJson(req, res, limit) {
    let size = 0;
    const chunks = [];
    for await (const chunk of req) {
      size += chunk.length;
      if (size > limit) {
        this.reply(res, 413, { error: "PayloadTooLarge" });
        return;
      }
      chunks.push(Buffer.from(chunk));
    }
    try {
      const value = JSON.parse(Buffer.concat(chunks).toString("utf8"));
      if (value && typeof value === "object" && !Array.isArray(value)) return value;
    } catch {
    }
    this.reply(res, 400, { error: "InvalidJson" });
    return;
  }
  reply(res, status, body) {
    res.writeHead(status, { "Content-Type": "application/json", "Cache-Control": "no-store" });
    res.end(JSON.stringify(body));
  }
  async handle(req, res) {
    if (req.headers.host !== `127.0.0.1:${this.actualPort}` || req.headers.origin !== this.options.origin) {
      const reason = req.headers.host !== `127.0.0.1:${this.actualPort}` ? "HostMismatch" : req.headers.origin === void 0 ? "OriginMissing" : "OriginMismatch";
      this.options.onRejected?.(reason, ["GET", "POST", "OPTIONS"].includes(req.method ?? "") ? req.method : "other");
      this.reply(res, 403, { error: "ForbiddenOrigin" });
      return;
    }
    res.setHeader("Access-Control-Allow-Origin", this.options.origin);
    res.setHeader("Vary", "Origin");
    if (req.method === "OPTIONS") {
      const headers = String(req.headers["access-control-request-headers"] ?? "").toLowerCase().split(",").map((h) => h.trim()).filter(Boolean);
      if (!["GET", "POST"].includes(String(req.headers["access-control-request-method"])) || headers.some((h) => !["authorization", "content-type"].includes(h))) {
        this.reply(res, 403, { error: "ForbiddenPreflight" });
        return;
      }
      res.writeHead(204, { "Access-Control-Allow-Methods": "GET, POST", "Access-Control-Allow-Headers": "Authorization, Content-Type" });
      res.end();
      return;
    }
    const actual = Buffer.from(req.headers.authorization ?? "");
    const expected = Buffer.from(`Bearer ${this.options.token}`);
    if (actual.length !== expected.length || !(0, import_node_crypto3.timingSafeEqual)(actual, expected)) {
      this.options.onRejected?.("Unauthorized", ["GET", "POST", "OPTIONS"].includes(req.method ?? "") ? req.method : "other");
      this.reply(res, 401, { error: "Unauthorized" });
      return;
    }
    if (req.method === "GET" && req.url === "/v1/tasks/next") {
      this.options.onContact?.();
      const task = this.options.probe.nextTask();
      this.options.onChanged?.();
      this.reply(res, 200, { task, ...this.options.probe.snapshot(), remote: !!this.options.remote?.wanted });
      return;
    }
    const remote = this.options.remote;
    if (remote && req.method === "POST" && ["/v1/remote/next", "/v1/remote/result"].includes(req.url ?? "")) {
      if ((req.headers["content-type"] ?? "").split(";")[0].trim() !== "application/json") {
        this.reply(res, 415, { error: "ExpectedJson" });
        return;
      }
      const input2 = await this.readJson(req, res, req.url === "/v1/remote/next" ? 64 : 4 * 1024 * 1024);
      if (input2 === void 0) return;
      if (req.url === "/v1/remote/next") {
        if (Object.keys(input2).length) {
          this.reply(res, 400, { error: "ExpectedEmptyPayload" });
          return;
        }
        let closed = false;
        res.once("close", () => {
          if (!res.writableEnded) closed = true;
        });
        const job = await remote.take();
        if (closed && job) {
          remote.complete(job.id, { error: "Undelivered" });
          return;
        }
        this.reply(res, 200, { request: job ?? null });
        return;
      }
      if (Object.keys(input2).some((key) => !["id", "result"].includes(key))) {
        this.reply(res, 400, { error: "InvalidPayload" });
        return;
      }
      this.reply(res, remote.complete(input2.id, input2.result) ? 200 : 409, { accepted: true });
      return;
    }
    if (req.method === "GET" && req.url === "/v1/status") {
      this.reply(res, 200, this.options.probe.snapshot());
      return;
    }
    if (req.method !== "POST" || !["/v1/tasks/result", "/v1/tasks/next", "/v1/bookshelf/result", "/v1/catalog/result", "/v1/chapter/result", "/v1/chapter/diagnostics"].includes(req.url ?? "")) {
      this.reply(res, 404, { error: "UnknownRoute" });
      return;
    }
    if ((req.headers["content-type"] ?? "").split(";")[0].trim() !== "application/json") {
      this.reply(res, 415, { error: "ExpectedJson" });
      return;
    }
    let size = 0;
    const chunks = [];
    for await (const chunk of req) {
      size += chunk.length;
      if (size > 16384) {
        this.reply(res, 413, { error: "PayloadTooLarge" });
        return;
      }
      chunks.push(Buffer.from(chunk));
    }
    let input;
    try {
      input = JSON.parse(Buffer.concat(chunks).toString("utf8"));
    } catch {
      this.reply(res, 400, { error: "InvalidJson" });
      return;
    }
    if (!input || typeof input !== "object" || Array.isArray(input) || Object.keys(input).some((key) => !["taskId", "report"].includes(key))) {
      this.reply(res, 400, { error: "InvalidPayload" });
      return;
    }
    if (req.url === "/v1/tasks/next") {
      if (Object.keys(input).length) {
        this.reply(res, 400, { error: "ExpectedEmptyPayload" });
        return;
      }
      this.options.onContact?.();
      const task = this.options.probe.nextTask();
      this.options.onChanged?.();
      this.reply(res, 200, { task, ...this.options.probe.snapshot(), remote: !!this.options.remote?.wanted });
      return;
    }
    const result = req.url === "/v1/chapter/diagnostics" ? this.options.probe.acceptChapterDiagnostics(input.taskId, input.report) : req.url === "/v1/chapter/result" ? this.options.probe.acceptChapter(input.taskId, input.report) : req.url === "/v1/catalog/result" ? this.options.probe.acceptCatalog(input.taskId, input.report) : req.url === "/v1/bookshelf/result" ? this.options.probe.acceptBookshelf(input.taskId, input.report) : this.options.probe.accept(input.taskId, input.report);
    if (result !== "accepted") {
      this.reply(res, result === "stale" ? 409 : 400, { error: result === "stale" ? "StaleTask" : "InvalidObservation" });
      return;
    }
    this.options.onChanged?.();
    this.reply(res, 200, { accepted: true, ...this.options.probe.snapshot() });
  }
};

// src/infrastructure/local-bridge/prepareCompanion.ts
var import_node_crypto4 = require("node:crypto");
var import_promises2 = require("node:fs/promises");
var import_node_path2 = require("node:path");
var companionFiles = ["manifest.json", "worker.js", "remote.js", "bookshelf.js", "login.js", "catalog.js", "chapter.js", "content.js", "status.html", "status.js"];
var obsoleteCompanionFiles = ["offscreen.html", "offscreen.js"];
async function readCompanionOrigin(extensionPath) {
  const manifest = JSON.parse(await (0, import_promises2.readFile)((0, import_node_path2.join)(extensionPath, "browser-extension", "manifest.json"), "utf8"));
  const id = (0, import_node_crypto4.createHash)("sha256").update(Buffer.from(manifest.key, "base64")).digest("hex").slice(0, 32).split("").map((c) => "abcdefghijklmnop"[parseInt(c, 16)]).join("");
  return `chrome-extension://${id}`;
}
async function readExistingPairingToken(storagePath) {
  try {
    const source = await (0, import_promises2.readFile)((0, import_node_path2.join)(storagePath, "companion", "pairing.js"), "utf8");
    return /^export const endpoint = "http:\/\/127\.0\.0\.1:\d{1,5}";\r?\nexport const token = "([a-f0-9]{64})";\r?\n?$/.exec(source)?.[1];
  } catch {
    return void 0;
  }
}
var buildOrigin = (build) => `https://b${build}.idlepage.invalid`;
function remotePattern(origin) {
  const url = new URL(origin);
  return `${url.protocol}//${url.hostname}/*`;
}
async function prepareCompanion(extensionPath, storagePath, endpoint, token, remotes = []) {
  const source = (0, import_node_path2.join)(extensionPath, "browser-extension");
  const origin = await readCompanionOrigin(extensionPath);
  const directory = (0, import_node_path2.join)(storagePath, "companion");
  await (0, import_promises2.mkdir)(directory, { recursive: true });
  const files = /* @__PURE__ */ new Map();
  for (const file of companionFiles) if (file !== "manifest.json") files.set(file, await (0, import_promises2.readFile)((0, import_node_path2.join)(source, file), "utf8"));
  const template = await (0, import_promises2.readFile)((0, import_node_path2.join)(source, "manifest.json"), "utf8");
  const build = (0, import_node_crypto4.createHash)("sha256").update([template, ...remotes, ...[...files].map(([name, text]) => `${name}
${text}`)].join("\0")).digest("hex").slice(0, 16);
  const paired = [...remotes, buildOrigin(build)];
  const manifest = JSON.parse(template);
  manifest.host_permissions = [.../* @__PURE__ */ new Set([...manifest.host_permissions, ...paired.map(remotePattern)])];
  files.set("manifest.json", JSON.stringify(manifest, null, 2) + "\n");
  for (const [file, text] of files) await (0, import_promises2.writeFile)((0, import_node_path2.join)(directory, file), text, "utf8");
  for (const file of obsoleteCompanionFiles) await (0, import_promises2.rm)((0, import_node_path2.join)(directory, file), { force: true });
  await (0, import_promises2.writeFile)((0, import_node_path2.join)(directory, "pairing.js"), `export const endpoint = ${JSON.stringify(endpoint)};
export const token = ${JSON.stringify(token)};
`, { encoding: "utf8", mode: 384 });
  await (0, import_promises2.writeFile)((0, import_node_path2.join)(directory, "pairing.json"), JSON.stringify({ endpoint, token, remotes: paired }) + "\n", { encoding: "utf8", mode: 384 });
  return { directory, origin };
}

// src/infrastructure/qidian/openEdgeExtensions.ts
var import_node_child_process = require("node:child_process");
var import_promises3 = require("node:fs/promises");
var import_node_path4 = require("node:path");

// src/infrastructure/qidian/edgeProfile.ts
var import_node_path3 = require("node:path");
function edgeProfile() {
  if (process.platform !== "win32" || !process.env.LOCALAPPDATA) throw new Error("WindowsEdgeRequired");
  return (0, import_node_path3.join)(process.env.LOCALAPPDATA, "IdlePage-Codex/edge-profile");
}

// src/infrastructure/qidian/openEdgeExtensions.ts
var companionDirectory;
function setCompanionDirectory(directory) {
  companionDirectory = directory;
}
function dedicatedEdgeArguments(profile, directory = companionDirectory) {
  return [
    `--user-data-dir=${profile}`,
    "--no-first-run",
    "--disable-sync",
    "--allow-browser-signin=false",
    "--disable-features=msImplicitSignin,msEdgeImplicitSignIn,msImplicitSignInFRE",
    "--hide-crash-restore-bubble",
    "--autoplay-policy=no-user-gesture-required",
    ...directory ? [`--load-extension=${directory}`] : []
  ];
}
async function openEdge(url, fresh = false) {
  if (process.platform !== "win32" || !process.env.LOCALAPPDATA) throw new Error("WindowsEdgeRequired");
  const candidates = [
    (0, import_node_path4.join)(process.env["ProgramFiles(x86)"] ?? "C:/Program Files (x86)", "Microsoft/Edge/Application/msedge.exe"),
    (0, import_node_path4.join)(process.env.ProgramFiles ?? "C:/Program Files", "Microsoft/Edge/Application/msedge.exe"),
    (0, import_node_path4.join)(process.env.LOCALAPPDATA, "Microsoft/Edge/Application/msedge.exe")
  ];
  let executable;
  for (const candidate of candidates) {
    try {
      await (0, import_promises3.access)(candidate);
      executable = candidate;
      break;
    } catch {
    }
  }
  if (!executable) throw new Error("EdgeNotFound");
  const profile = edgeProfile();
  await (0, import_promises3.mkdir)(profile, { recursive: true });
  if (fresh) await (0, import_promises3.rm)((0, import_node_path4.join)(profile, "Default", "Sessions"), { recursive: true, force: true }).catch(() => {
  });
  const child = (0, import_node_child_process.spawn)(executable, [...dedicatedEdgeArguments(profile), url], { detached: true, stdio: "ignore", windowsHide: true });
  await new Promise((resolve3, reject) => {
    child.once("spawn", resolve3);
    child.once("error", reject);
  });
  child.unref();
}
async function openEdgeExtensions() {
  await openEdge("edge://extensions/");
}
async function openDedicatedEdge() {
  await openEdge("about:blank", true);
}

// src/infrastructure/qidian/EdgeLifetime.ts
var import_node_child_process3 = require("node:child_process");
var import_node_crypto5 = require("node:crypto");
var import_promises4 = require("node:fs/promises");
var import_node_path6 = require("node:path");

// src/infrastructure/qidian/EdgeWindowControl.ts
var import_node_child_process2 = require("node:child_process");
var import_node_path5 = require("node:path");
var edgeWindowScript = String.raw`
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
try {
  if ($env:IDLEPAGE_WINDOW_ACTION -notin @('inspect', 'show', 'hide', 'close', 'watch')) { throw 'InvalidAction' }
  $profile = [IO.Path]::GetFullPath($env:IDLEPAGE_WINDOW_PROFILE).TrimEnd('\')
  Add-Type -TypeDefinition @'
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class IdlePageWindows {
  public delegate bool Callback(IntPtr window, IntPtr data);
  [DllImport("user32.dll")] static extern bool EnumWindows(Callback callback, IntPtr data);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int count);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr window, uint command);
  [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
  [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr window, int command);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wparam, IntPtr lparam);
  [DllImport("shell32.dll", CharSet=CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string command, out int count);
  [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);
  public static string[] Arguments(string command) {
    int count; IntPtr memory = CommandLineToArgvW(command, out count);
    if (memory == IntPtr.Zero) throw new InvalidOperationException();
    try {
      var result = new string[count];
      for (int i=0; i<count; i++) result[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(memory, i*IntPtr.Size));
      return result;
    } finally { LocalFree(memory); }
  }
  public static IntPtr[] Windows(uint process) {
    var result = new List<IntPtr>();
    bool ok = EnumWindows(delegate(IntPtr window, IntPtr data) {
      uint owner; GetWindowThreadProcessId(window, out owner);
      var name = new StringBuilder(256); GetClassName(window, name, name.Capacity);
      if (owner == process && name.ToString() == "Chrome_WidgetWin_1" && GetWindow(window, 4) == IntPtr.Zero) result.Add(window);
      return true;
    }, IntPtr.Zero);
    if (!ok) throw new InvalidOperationException();
    return result.ToArray();
  }
}
'@
  function Get-IdlePageRoots {
    Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object {
    if (-not $_.CommandLine) { return $false }
    $arguments = [IdlePageWindows]::Arguments($_.CommandLine)
    if (@($arguments | Where-Object { $_ -eq '--type' -or $_.StartsWith('--type=') }).Count -gt 0) { return $false }
    $profiles = @()
    for ($i = 1; $i -lt $arguments.Length; $i++) {
      if ($arguments[$i].StartsWith('--user-data-dir=')) { $profiles += $arguments[$i].Substring(16) }
      elseif ($arguments[$i] -eq '--user-data-dir' -and $i + 1 -lt $arguments.Length) { $i++; $profiles += $arguments[$i] }
    }
    if ($profiles.Count -ne 1 -or -not [IO.Path]::IsPathRooted($profiles[0])) { return $false }
    return [IO.Path]::GetFullPath($profiles[0]).TrimEnd('\') -eq $profile
    }
  }
  function Close-IdlePageBrowser {
    $targets = @(Get-IdlePageRoots)
    if ($targets.Count -eq 0) { return 'not-running' }
    if ($targets.Count -ne 1) { return 'ambiguous' }
    $target = $targets[0]
    foreach ($window in [IdlePageWindows]::Windows([uint32]$target.ProcessId)) {
      if (-not [IdlePageWindows]::PostMessage($window, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)) { throw 'CloseFailed' }
    }
    # Give Edge time to flush its session. Background-mode residue is then
    # terminated only after rechecking the exact root identity and creation time.
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
      if (-not (Get-Process -Id $target.ProcessId -ErrorAction SilentlyContinue)) { return 'closed' }
      Start-Sleep -Milliseconds 100
    }
    $remaining = @(Get-IdlePageRoots)
    if ($remaining.Count -eq 0) { return 'closed' }
    if ($remaining.Count -ne 1 -or $remaining[0].ProcessId -ne $target.ProcessId -or $remaining[0].CreationDate -ne $target.CreationDate) { return 'ambiguous' }
    & (Join-Path $env:SystemRoot 'System32/taskkill.exe') /PID $target.ProcessId /T /F 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0 -and (Get-Process -Id $target.ProcessId -ErrorAction SilentlyContinue)) { throw 'TerminateFailed' }
    return 'closed'
  }
  if ($env:IDLEPAGE_WINDOW_ACTION -eq 'watch') {
    if ($env:IDLEPAGE_BROWSER_MUTEX -notmatch '^[a-f0-9]{64}$' -or $env:IDLEPAGE_BROWSER_OWNER -notmatch '^\d+$') { throw 'InvalidOwner' }
    $encoding = New-Object System.Text.UTF8Encoding($false)
    $runtime = $env:IDLEPAGE_BROWSER_RUNTIME
    $mutex = New-Object Threading.Mutex($false, ('Local\IdlePageBrowser-' + $env:IDLEPAGE_BROWSER_MUTEX))
    $claimed = $false
    try { $claimed = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $claimed = $true }
    if (-not $claimed) {
      [IO.File]::WriteAllText((Join-Path $runtime 'ready.json'), '{"status":"busy"}', $encoding)
      $mutex.Dispose(); return
    }
    try {
      $owner = Get-Process -Id ([int]$env:IDLEPAGE_BROWSER_OWNER) -ErrorAction SilentlyContinue
      if ($owner) {
        $birth = $owner.StartTime.ToUniversalTime().Ticks
        [IO.File]::WriteAllText((Join-Path $runtime 'ready.json'), (@{status='ready'; watcherId=$PID} | ConvertTo-Json -Compress), $encoding)
        while (-not (Test-Path -LiteralPath (Join-Path $runtime 'stop'))) {
          $current = Get-Process -Id $owner.Id -ErrorAction SilentlyContinue
          if (-not $current -or $current.StartTime.ToUniversalTime().Ticks -ne $birth) { break }
          Start-Sleep -Milliseconds 500
        }
      }
    } finally {
      try { $closed = Close-IdlePageBrowser } catch { $closed = 'failed' }
      [IO.File]::WriteAllText((Join-Path $runtime 'exit.json'), (@{status=$closed} | ConvertTo-Json -Compress), $encoding)
      $mutex.ReleaseMutex(); $mutex.Dispose()
    }
    return
  }
  if ($env:IDLEPAGE_WINDOW_ACTION -eq 'close') {
    @{ status=(Close-IdlePageBrowser); windows=0; visible=0 } | ConvertTo-Json -Compress
    return
  }
  $roots = @(Get-IdlePageRoots)
  $result = @{ status='ok'; windows=0; visible=0 }
  if ($roots.Count -eq 0) { $result.status='not-running' }
  elseif ($roots.Count -ne 1) { $result.status='ambiguous' }
  else {
    $windows = @([IdlePageWindows]::Windows([uint32]$roots[0].ProcessId))
    $result.windows = $windows.Count
    if ($windows.Count -eq 0) { $result.status='no-window' }
    elseif ($env:IDLEPAGE_WINDOW_ACTION -ne 'inspect') {
      $command = if ($env:IDLEPAGE_WINDOW_ACTION -eq 'hide') { 0 } else { 4 }
      $wantedVisible = $env:IDLEPAGE_WINDOW_ACTION -eq 'show'
      foreach ($window in $windows) {
        if (-not [IdlePageWindows]::IsWindow($window)) { throw 'WindowGone' }
        if ([IdlePageWindows]::IsWindowVisible($window) -ne $wantedVisible) {
          if (-not [IdlePageWindows]::ShowWindowAsync($window, $command)) { throw 'ControlFailed' }
        }
      }
      # ShowWindowAsync only posts a message: verify the actual resulting state.
      for ($attempt = 0; $attempt -lt 20; $attempt++) {
        $pending = @($windows | Where-Object { -not [IdlePageWindows]::IsWindow($_) -or [IdlePageWindows]::IsWindowVisible($_) -ne $wantedVisible })
        if ($pending.Count -eq 0) { break }
        Start-Sleep -Milliseconds 50
      }
      if ($pending.Count -ne 0) { throw 'StateNotApplied' }
    }
    $result.visible = @($windows | Where-Object { [IdlePageWindows]::IsWindowVisible($_) }).Count
  }
  $result | ConvertTo-Json -Compress
} catch {
  @{ status='failed'; windows=0; visible=0 } | ConvertTo-Json -Compress
}
`;
var EdgeWindowControl = class {
  async control(action) {
    const profile = edgeProfile();
    const executable = (0, import_node_path5.join)(process.env.SystemRoot ?? "C:/Windows", "System32/WindowsPowerShell/v1.0/powershell.exe");
    const stdout = await new Promise((resolve3, reject) => {
      (0, import_node_child_process2.execFile)(executable, ["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", Buffer.from(edgeWindowScript, "utf16le").toString("base64")], {
        windowsHide: true,
        timeout: 15e3,
        maxBuffer: 16384,
        env: { ...process.env, IDLEPAGE_WINDOW_PROFILE: profile, IDLEPAGE_WINDOW_ACTION: action }
      }, (error, stdout2) => error ? reject(new Error("EdgeWindowControlFailed")) : resolve3(stdout2));
    });
    const result = JSON.parse(stdout.replace(/^\uFEFF/, "").trim());
    if (!["ok", "not-running", "no-window", "ambiguous", "failed"].includes(result.status) || !Number.isSafeInteger(result.windows) || !Number.isSafeInteger(result.visible) || result.windows < 0 || result.visible < 0 || result.visible > result.windows) throw new Error("InvalidWindowControlResult");
    return result;
  }
};

// src/infrastructure/qidian/EdgeLifetime.ts
var EdgeLifetime = class {
  constructor(storage) {
    this.storage = storage;
  }
  storage;
  starting;
  runtime;
  stopped = false;
  launches = Promise.resolve();
  start() {
    if (this.stopped) return Promise.reject(new Error("BrowserLifetimeStopped"));
    if (!this.starting) {
      const result = this.attach();
      this.starting = result;
      void result.catch(() => {
        if (this.starting === result) this.starting = void 0;
      });
    }
    return this.starting;
  }
  launch(operation) {
    const result = this.launches.then(async () => {
      await this.start();
      if (this.stopped) throw new Error("BrowserLifetimeStopped");
      await operation();
    });
    this.launches = result.catch(() => {
    });
    return result;
  }
  async attach() {
    const profile = edgeProfile();
    const runtime = (0, import_node_path6.join)((0, import_node_path6.resolve)(this.storage), "browser-runtime", (0, import_node_crypto5.randomUUID)());
    await (0, import_promises4.mkdir)(runtime, { recursive: true });
    this.runtime = runtime;
    const bootstrap = String.raw`$ErrorActionPreference='Stop'
Start-Process -WindowStyle Hidden -FilePath (Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe') -ArgumentList @('-NoLogo','-NoProfile','-NonInteractive','-EncodedCommand',$env:IDLEPAGE_WATCH_SCRIPT)`;
    await new Promise((resolveStart, reject) => (0, import_node_child_process3.execFile)(
      (0, import_node_path6.join)(process.env.SystemRoot ?? "C:/Windows", "System32/WindowsPowerShell/v1.0/powershell.exe"),
      ["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", Buffer.from(bootstrap, "utf16le").toString("base64")],
      {
        windowsHide: true,
        timeout: 5e3,
        maxBuffer: 1024,
        env: {
          ...process.env,
          IDLEPAGE_WATCH_SCRIPT: Buffer.from(edgeWindowScript, "utf16le").toString("base64"),
          IDLEPAGE_WINDOW_ACTION: "watch",
          IDLEPAGE_WINDOW_PROFILE: profile,
          IDLEPAGE_BROWSER_OWNER: String(process.pid),
          IDLEPAGE_BROWSER_RUNTIME: runtime,
          IDLEPAGE_BROWSER_MUTEX: (0, import_node_crypto5.createHash)("sha256").update(profile.toLowerCase()).digest("hex")
        }
      },
      (error) => error ? reject(new Error("BrowserGuardianLaunchFailed")) : resolveStart()
    ));
    for (let i = 0; i < 40; i++) {
      const ready = await this.read("ready.json");
      if (ready?.status === "ready") return;
      if (ready) throw new Error("BrowserLifetimeBusy");
      await new Promise((resolve3) => setTimeout(resolve3, 200));
    }
    await (0, import_promises4.writeFile)((0, import_node_path6.join)(runtime, "stop"), "stop");
    throw new Error("BrowserLifetimeUnavailable");
  }
  async stop() {
    this.stopped = true;
    if (!this.starting) return;
    try {
      await this.starting;
    } catch {
      return;
    }
    await this.launches;
    if (!this.runtime) return;
    await (0, import_promises4.writeFile)((0, import_node_path6.join)(this.runtime, "stop"), "stop");
    for (let i = 0; i < 40; i++) {
      const exit = await this.read("exit.json");
      if (exit) {
        if (!["closed", "not-running"].includes(exit.status)) throw new Error("BrowserCleanupFailed");
        return;
      }
      await new Promise((resolve3) => setTimeout(resolve3, 100));
    }
  }
  async read(file) {
    try {
      return JSON.parse(await (0, import_promises4.readFile)((0, import_node_path6.join)(this.runtime, file), "utf8"));
    } catch {
      return void 0;
    }
  }
};
// Annotate the CommonJS export names for ESM import in node:
0 && (module.exports = {
  BrowserVisibility,
  BrowserWindowController,
  EdgeLifetime,
  EdgeWindowControl,
  LocalBridgeServer,
  QidianAccessProbe,
  ReadingCache,
  buildOrigin,
  catalogStructure,
  companionFiles,
  dedicatedEdgeArguments,
  edgeWindowScript,
  obsoleteCompanionFiles,
  openDedicatedEdge,
  openEdgeExtensions,
  parseCacheEntry,
  prepareCompanion,
  readCompanionOrigin,
  readExistingPairingToken,
  remotePattern,
  setCompanionDirectory
});
