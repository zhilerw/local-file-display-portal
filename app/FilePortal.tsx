"use client";

import {
  useDeferredValue,
  useEffect,
  useMemo,
  useRef,
  useState,
} from "react";

type FileRecord = {
  p: string;
  n: string;
  e: string;
  s: number;
  m: string;
  c: string;
  t: string;
  v: "text" | "image" | "video" | "audio" | "pdf" | "none";
  x: 0 | 1;
  o: string;
};

type Catalog = {
  selected?: boolean;
  generatedAt: string;
  source: { label: string; root: string };
  summary: {
    files: number;
    folders: number;
    bytes: number;
    coreFiles: number;
    coreBytes: number;
    errors: number;
  };
  categories: Record<string, { files: number; coreFiles: number; bytes: number }>;
  topLevel: Record<string, { files: number; coreFiles: number; bytes: number; modified: string }>;
  files: FileRecord[];
};

type IndexState = Pick<Catalog, "selected" | "generatedAt" | "source" | "summary">;

type CategoryMeta = {
  id: string;
  label: string;
  short: string;
  description: string;
  tone: string;
};

const CATEGORIES: CategoryMeta[] = [
  { id: "featured", label: "综合项目", short: "PRJ", description: "完整系统、源码与交付包", tone: "indigo" },
  { id: "python", label: "Python", short: "PY", description: "练习、Django 与数据代码", tone: "blue" },
  { id: "web", label: "Web 前端", short: "WEB", description: "HTML、CSS、脚本与网页素材", tone: "cyan" },
  { id: "cpp", label: "C / C++", short: "C++", description: "算法练习与多 IDE 工程", tone: "orange" },
  { id: "java", label: "Java", short: "JV", description: "基础代码与 IDE 工程", tone: "violet" },
  { id: "database", label: "数据库", short: "SQL", description: "MySQL 脚本与结构化数据", tone: "green" },
  { id: "network", label: "网络实验", short: "NET", description: "eNSP 拓扑与实验文档", tone: "sky" },
  { id: "electronics", label: "电子仿真", short: "PCB", description: "Proteus 工程与备份", tone: "rose" },
  { id: "media", label: "媒体与归档", short: "ARC", description: "图片、视频与压缩归档", tone: "gold" },
  { id: "config", label: "工具配置", short: "CFG", description: "编辑器与工作区配置", tone: "slate" },
];

const TYPE_LABELS: Record<string, string> = {
  all: "全部类型",
  code: "源码",
  document: "文档",
  image: "图片",
  video: "视频",
  audio: "音频",
  data: "数据",
  project: "工程文件",
  archive: "压缩包",
  binary: "二进制",
  other: "其他",
};

const TYPE_MARKS: Record<string, string> = {
  code: "</>",
  document: "DOC",
  image: "IMG",
  video: "VID",
  audio: "AUD",
  data: "DAT",
  project: "PRJ",
  archive: "ZIP",
  binary: "BIN",
  other: "FILE",
};

const PAGE_SIZE = 10;

function formatNumber(value?: number) {
  return typeof value === "number" ? new Intl.NumberFormat("zh-CN").format(value) : "—";
}

function formatBytes(value?: number) {
  if (typeof value !== "number") return "—";
  if (value === 0) return "0 B";
  const units = ["B", "KB", "MB", "GB", "TB"];
  const index = Math.min(Math.floor(Math.log(value) / Math.log(1024)), units.length - 1);
  const amount = value / 1024 ** index;
  return `${amount.toLocaleString("zh-CN", { maximumFractionDigits: index > 1 ? 1 : 0 })} ${units[index]}`;
}

function formatDate(value?: string, includeTime = false) {
  if (!value) return "—";
  return new Intl.DateTimeFormat("zh-CN", {
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    ...(includeTime ? { hour: "2-digit", minute: "2-digit" } : {}),
  }).format(new Date(value));
}

function categoryMeta(id: string) {
  return CATEGORIES.find((category) => category.id === id) ?? CATEGORIES.at(-1)!;
}

function fileHref(file: FileRecord, mode?: "text") {
  const query = new URLSearchParams({ path: file.p });
  if (mode) query.set("mode", mode);
  return `/api/file?${query.toString()}`;
}

function fullLocalPath(root: string, relative: string) {
  return `${root.replace(/[\\/]+$/, "")}\\${relative.replaceAll("/", "\\")}`;
}

function Highlight({ text, query }: { text: string; query: string }) {
  const needle = query.trim().split(/\s+/)[0];
  if (!needle) return text;
  const index = text.toLocaleLowerCase("zh-CN").indexOf(needle.toLocaleLowerCase("zh-CN"));
  if (index < 0) return text;
  return (
    <>
      {text.slice(0, index)}
      <mark>{text.slice(index, index + needle.length)}</mark>
      {text.slice(index + needle.length)}
    </>
  );
}

function PreviewPane({ file, root, onClose }: { file: FileRecord; root: string; onClose: () => void }) {
  const [textState, setTextState] = useState<{ path: string; content: string; truncated: boolean; error: string }>({
    path: "",
    content: "",
    truncated: false,
    error: "",
  });
  const [copyState, setCopyState] = useState("复制完整路径");

  useEffect(() => {
    const controller = new AbortController();
    if (file.v !== "text") {
      return () => controller.abort();
    }

    fetch(fileHref(file, "text"), { cache: "no-store", signal: controller.signal })
      .then(async (response) => {
        const data = await response.json();
        if (!response.ok) throw new Error(data.error || "无法读取文本预览");
        return data as { content: string; truncated: boolean };
      })
      .then((data) => setTextState({ path: file.p, content: data.content, truncated: data.truncated, error: "" }))
      .catch((error) => {
        if (error.name !== "AbortError") {
          setTextState({ path: file.p, content: "", truncated: false, error: error.message });
        }
      });

    return () => controller.abort();
  }, [file]);

  async function copyPath() {
    const value = fullLocalPath(root, file.p);
    try {
      await navigator.clipboard.writeText(value);
    } catch {
      const textarea = document.createElement("textarea");
      textarea.value = value;
      textarea.style.position = "fixed";
      textarea.style.opacity = "0";
      document.body.appendChild(textarea);
      textarea.select();
      document.execCommand("copy");
      textarea.remove();
    }
    setCopyState("路径已复制");
    window.setTimeout(() => setCopyState("复制完整路径"), 1800);
  }

  const activeTextState = textState.path === file.p ? textState : { path: file.p, content: "", truncated: false, error: "" };
  const isTextLoading = file.v === "text" && textState.path !== file.p && !activeTextState.error;
  const lines = activeTextState.content.split(/\r?\n/).slice(0, 500);
  const inlinePreview = file.v !== "none";
  const actionLabel = inlinePreview ? "在新标签页打开" : "获取只读副本";

  return (
    <aside className="preview-panel" aria-label="文件预览">
      <div className="preview-heading">
        <div>
          <span className="eyebrow">只读预览</span>
          <h3 title={file.n}>{file.n}</h3>
        </div>
        <button className="icon-button" type="button" onClick={onClose} aria-label="关闭预览">×</button>
      </div>

      <div className={`preview-stage preview-${file.v}`}>
        {file.v === "image" && <img src={fileHref(file)} alt={file.n} />}
        {file.v === "video" && <video src={fileHref(file)} controls preload="metadata" />}
        {file.v === "audio" && <audio src={fileHref(file)} controls preload="metadata" />}
        {file.v === "pdf" && <iframe src={fileHref(file)} title={`${file.n} PDF 预览`} />}
        {isTextLoading && <div className="preview-message"><span className="loading-dot" />正在读取文本…</div>}
        {file.v === "text" && activeTextState.error && <div className="preview-message preview-error">{activeTextState.error}</div>}
        {file.v === "text" && !isTextLoading && !activeTextState.error && (
          <div className="code-preview" role="region" aria-label="文本内容">
            {lines.map((line, index) => (
              <div className="code-line" key={`${index}-${line.slice(0, 12)}`}>
                <span>{index + 1}</span>
                <code>{line || " "}</code>
              </div>
            ))}
            {(activeTextState.truncated || activeTextState.content.split(/\r?\n/).length > 500) && (
              <div className="truncated-note">为保持流畅，仅展示文件开头部分。</div>
            )}
          </div>
        )}
        {file.v === "none" && (
          <div className="unsupported-preview">
            <span className="file-glyph">{TYPE_MARKS[file.t] ?? "FILE"}</span>
            <strong>此类型不在网页中直接执行</strong>
            <p>门户只展示元数据并提供只读文件副本，避免自动运行或解压。</p>
          </div>
        )}
      </div>

      <dl className="file-details">
        <div><dt>类型</dt><dd>{TYPE_LABELS[file.t] ?? "其他"}{file.e ? ` · .${file.e}` : ""}</dd></div>
        <div><dt>大小</dt><dd>{formatBytes(file.s)}</dd></div>
        <div><dt>修改时间</dt><dd>{formatDate(file.m, true)}</dd></div>
        <div><dt>分类</dt><dd>{categoryMeta(file.c).label}{file.o ? ` · ${file.o}` : ""}</dd></div>
        <div className="detail-path"><dt>相对路径</dt><dd>{file.p}</dd></div>
      </dl>

      <div className="preview-actions">
        <a className="primary-action" href={fileHref(file)} target="_blank" rel="noreferrer" download={inlinePreview ? undefined : file.n}>
          {actionLabel}<span aria-hidden="true">↗</span>
        </a>
        <button className="secondary-action" type="button" onClick={copyPath}>{copyState}</button>
      </div>
      <p className="readonly-note"><span aria-hidden="true">●</span> 仅进行本地只读访问，不提供编辑、重命名或删除操作。</p>
    </aside>
  );
}

export function FilePortal() {
  const [catalog, setCatalog] = useState<Catalog | null>(null);
  const [loadError, setLoadError] = useState("");
  const [query, setQuery] = useState("");
  const deferredQuery = useDeferredValue(query);
  const [scope, setScope] = useState<"core" | "all">("core");
  const [activeCategory, setActiveCategory] = useState("all");
  const [activeType, setActiveType] = useState("all");
  const [activeTop, setActiveTop] = useState("all");
  const [sortBy, setSortBy] = useState<"recent" | "name" | "size">("recent");
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<FileRecord | null>(null);
  const explorerRef = useRef<HTMLElement | null>(null);
  const catalogSignatureRef = useRef("");

  useEffect(() => {
    const controller = new AbortController();
    let loading = false;

    function signature(value: Pick<Catalog, "selected" | "generatedAt" | "source">) {
      return `${value.generatedAt}|${value.selected === false ? "none" : value.source.root}`;
    }

    async function loadCatalog() {
      if (loading) return;
      loading = true;
      try {
        const response = await fetch(`/file-index.json?t=${Date.now()}`, { cache: "no-store", signal: controller.signal });
        if (!response.ok) throw new Error(`索引加载失败（${response.status}）`);
        const nextCatalog = await response.json() as Catalog;
        catalogSignatureRef.current = signature(nextCatalog);
        setCatalog(nextCatalog);
        setSelected(null);
        setPage(1);
        setLoadError("");
      } catch (error) {
        if (error instanceof Error && error.name !== "AbortError") setLoadError(error.message);
      } finally {
        loading = false;
      }
    }

    async function checkIndexState() {
      try {
        const response = await fetch(`/file-index-state.json?t=${Date.now()}`, { cache: "no-store", signal: controller.signal });
        if (!response.ok) return;
        const nextState = await response.json() as IndexState;
        if (signature(nextState) !== catalogSignatureRef.current) await loadCatalog();
      } catch (error) {
        if (error instanceof Error && error.name === "AbortError") return;
      }
    }

    void loadCatalog();
    const interval = window.setInterval(checkIndexState, 2000);
    return () => {
      window.clearInterval(interval);
      controller.abort();
    };
  }, []);

  const filteredFiles = useMemo(() => {
    if (!catalog) return [];
    const terms = deferredQuery.trim().toLocaleLowerCase("zh-CN").split(/\s+/).filter(Boolean);
    const rows = catalog.files.filter((file) => {
      if (scope === "core" && file.x) return false;
      if (activeCategory !== "all" && file.c !== activeCategory) return false;
      if (activeType !== "all" && file.t !== activeType) return false;
      if (activeTop !== "all" && file.p !== activeTop && !file.p.startsWith(`${activeTop}/`)) return false;
      if (terms.length) {
        const haystack = `${file.n} ${file.p} ${file.e} ${file.o} ${categoryMeta(file.c).label}`.toLocaleLowerCase("zh-CN");
        if (!terms.every((term) => haystack.includes(term))) return false;
      }
      return true;
    });

    rows.sort((a, b) => {
      if (sortBy === "name") return a.n.localeCompare(b.n, "zh-CN", { numeric: true, sensitivity: "base" });
      if (sortBy === "size") return b.s - a.s || a.n.localeCompare(b.n, "zh-CN");
      return b.m.localeCompare(a.m) || a.n.localeCompare(b.n, "zh-CN");
    });
    return rows;
  }, [catalog, deferredQuery, scope, activeCategory, activeType, activeTop, sortBy]);

  const totalPages = Math.max(1, Math.ceil(filteredFiles.length / PAGE_SIZE));
  const visibleFiles = filteredFiles.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);
  const topEntries = useMemo(() => {
    if (!catalog) return [];
    return Object.entries(catalog.topLevel).sort((a, b) => b[1].coreFiles - a[1].coreFiles || a[0].localeCompare(b[0], "zh-CN"));
  }, [catalog]);

  function browseCategory(category: string, top = "all") {
    setActiveCategory(category);
    setActiveTop(top);
    setScope("core");
    setPage(1);
    window.setTimeout(() => explorerRef.current?.scrollIntoView({ behavior: "smooth", block: "start" }), 0);
  }

  function clearFilters() {
    setQuery("");
    setScope("core");
    setActiveCategory("all");
    setActiveType("all");
    setActiveTop("all");
    setSortBy("recent");
    setPage(1);
  }

  function updateQuery(value: string) {
    setQuery(value);
    setPage(1);
  }

  function updateScope(value: "core" | "all") {
    setScope(value);
    setPage(1);
  }

  function updateCategory(value: string) {
    setActiveCategory(value);
    setPage(1);
  }

  function updateTop(value: string) {
    setActiveTop(value);
    setPage(1);
  }

  function updateType(value: string) {
    setActiveType(value);
    setPage(1);
  }

  function updateSort(value: "recent" | "name" | "size") {
    setSortBy(value);
    setPage(1);
  }

  const hasSource = Boolean(catalog && catalog.selected !== false && catalog.source.root);
  const sourceLabel = hasSource ? catalog?.source.label || catalog?.source.root : "未选择目录";
  const projectStats = catalog?.categories.featured;
  const latestCore = catalog?.files.filter((file) => !file.x).reduce<FileRecord | null>((latest, file) => !latest || file.m > latest.m ? file : latest, null);

  return (
    <main>
      <header className="site-header">
        <a className="brand" href="#top" aria-label="返回顶部">
          <span className="brand-mark">本</span>
          <span><strong>本地文件展示门户</strong><small>LOCAL FILE DISPLAY PORTAL · v1.0.0</small></span>
        </a>
        <nav aria-label="页面导航">
          {hasSource && <a href="#collections">分类</a>}
          <a href="#explorer">文件浏览</a>
          <a href="#about">关于</a>
        </nav>
        <span className="readonly-badge"><i />{catalog && !hasSource ? "等待选择目录" : "本地只读"}</span>
      </header>

      <section className="hero" id="top">
        <div className="hero-copy">
          <span className="kicker"><i /> {sourceLabel} · DIGITAL ARCHIVE</span>
          {catalog && !hasSource ? (
            <>
              <h1>尚未选择<br />要展示的<span>文件目录。</span></h1>
              <p>请在本地文件展示门户管理器的“文件索引”页面选择一个目录。完成只读索引后，本页面会自动同步更新。</p>
              <div className="hero-waiting"><i />门户已就绪，等待选择目录</div>
            </>
          ) : (
            <>
              <h1>把 <em>{formatNumber(catalog?.summary.files)}</em> 个文件，<br />整理成一座清晰可逛的<br /><span>数字档案馆。</span></h1>
              <p>集中展示学习代码、网络实验与项目成果。作品内容优先呈现，技术依赖默认收起，但每一个文件都可被检索。</p>
              <div className="hero-actions">
                <a className="hero-primary" href="#explorer">开始浏览 <span aria-hidden="true">↓</span></a>
                {projectStats && projectStats.files > 0 && <button type="button" onClick={() => browseCategory("featured", "lab-equipment-reservation-system")}>查看精选项目 <span aria-hidden="true">↗</span></button>}
              </div>
            </>
          )}
        </div>

        <div className="hero-dashboard" aria-label="档案概览">
          <div className="dashboard-orbit orbit-one" />
          <div className="dashboard-orbit orbit-two" />
          <div className="dashboard-center">
            <span>作品视图</span>
            <strong>{formatNumber(catalog?.summary.coreFiles)}</strong>
            <small>项核心内容</small>
          </div>
          <div className="metric-card metric-files"><span>全部文件</span><strong>{formatNumber(catalog?.summary.files)}</strong><small>100% 可检索</small></div>
          <div className="metric-card metric-folders"><span>目录层级</span><strong>{formatNumber(catalog?.summary.folders)}</strong><small>个文件夹</small></div>
          <div className="metric-card metric-size"><span>档案体量</span><strong>{formatBytes(catalog?.summary.bytes)}</strong><small>仅读取元数据</small></div>
          <div className="metric-card metric-safe"><span className="safe-dot" />源目录安全<strong>0</strong><small>项写入操作</small></div>
        </div>
      </section>

      <section className="trust-strip" aria-label="门户特性">
        <span><b>01</b> 全量索引</span>
        <span><b>02</b> 智能折叠技术文件</span>
        <span><b>03</b> 本地安全预览</span>
        <span><b>04</b> 中文路径友好</span>
      </section>

      {hasSource && projectStats && projectStats.files > 0 && <section className="featured-section" aria-labelledby="featured-title">
        <div className="section-heading">
          <div><span className="eyebrow">FEATURED PROJECT</span><h2 id="featured-title">精选项目</h2></div>
          <p>从完整项目到细小练习，让成果本身站在视线中央。</p>
        </div>
        <article className="featured-card">
          <div className="featured-content">
            <span className="project-index">01 / 综合系统</span>
            <h3>实验室设备<br />预约管理系统</h3>
            <p>一个结构完整的综合项目，包含 Java 后端、前端界面、数据库脚本、运行环境与交付归档。</p>
            <div className="tag-row"><span>Java</span><span>Maven</span><span>MySQL</span><span>Web</span></div>
            <button type="button" onClick={() => browseCategory("featured", "lab-equipment-reservation-system")}>浏览项目文件 <span aria-hidden="true">→</span></button>
          </div>
          <div className="featured-visual" aria-hidden="true">
            <div className="project-window">
              <div className="window-top"><i /><i /><i /><span>project / overview</span></div>
              <div className="window-body">
                <div className="tree-column"><b>LAB SYSTEM</b><span>▾ src</span><span className="indent">▸ main / java</span><span className="indent">▸ resources</span><span>▸ database</span><span>▸ docs</span><span>· README.md</span></div>
                <div className="code-column"><span>PROJECT HEALTH</span><strong>{formatNumber(projectStats?.coreFiles)}<small> 核心文件</small></strong><div className="code-bars"><i /><i /><i /><i /><i /></div><p>{formatNumber(projectStats?.files)} 项完整索引</p></div>
              </div>
            </div>
            <span className="floating-chip chip-one">Spring / Java</span>
            <span className="floating-chip chip-two">2026 · UPDATED</span>
          </div>
        </article>
      </section>}

      {hasSource && <section className="collections-section" id="collections" aria-labelledby="collections-title">
        <div className="section-heading">
          <div><span className="eyebrow">COLLECTIONS</span><h2 id="collections-title">按领域浏览</h2></div>
          <p>IDE 只是工具，知识领域才是主线。选择一个分类即可进入对应文件。</p>
        </div>
        <div className="collection-grid">
          {CATEGORIES.map((category, index) => {
            const stats = catalog?.categories[category.id];
            return (
              <button className={`collection-card tone-${category.tone}`} key={category.id} type="button" onClick={() => browseCategory(category.id)}>
                <span className="collection-number">{String(index + 1).padStart(2, "0")}</span>
                <span className="collection-mark">{category.short}</span>
                <strong>{category.label}</strong>
                <small>{category.description}</small>
                <span className="collection-footer"><b>{formatNumber(stats?.coreFiles)}</b> 项作品内容 <i>→</i></span>
              </button>
            );
          })}
        </div>
      </section>}

      <section className="explorer-section" id="explorer" ref={explorerRef} aria-labelledby="explorer-title">
        <div className="section-heading explorer-heading">
          <div><span className="eyebrow">LOCAL FILE EXPLORER</span><h2 id="explorer-title">文件浏览器</h2></div>
          <p>搜索文件名、路径、扩展名或工具标签；选择一项即可打开右侧只读预览。</p>
        </div>

        {hasSource && <div className="search-shell">
          <label className="search-box">
            <span aria-hidden="true">⌕</span>
            <input value={query} onChange={(event) => updateQuery(event.target.value)} placeholder="搜索文件名、路径或扩展名…" aria-label="搜索文件" />
            {query && <button type="button" onClick={() => updateQuery("")} aria-label="清空搜索">×</button>}
          </label>
          <div className="scope-switch" role="group" aria-label="文件范围">
            <button className={scope === "core" ? "active" : ""} type="button" onClick={() => updateScope("core")}>作品文件 <span>{formatNumber(catalog?.summary.coreFiles)}</span></button>
            <button className={scope === "all" ? "active" : ""} type="button" onClick={() => updateScope("all")}>显示全部 <span>{formatNumber(catalog?.summary.files)}</span></button>
          </div>
        </div>}

        <div className={`explorer-layout ${!hasSource ? "without-index" : selected ? "with-preview" : ""}`}>
          {hasSource && <aside className="folder-sidebar" aria-label="目录与分类筛选">
            <div className="sidebar-section">
              <span className="sidebar-label">领域</span>
              <button className={activeCategory === "all" ? "active" : ""} type="button" onClick={() => updateCategory("all")}><span className="nav-symbol">ALL</span>全部领域<b>{scope === "core" ? formatNumber(catalog?.summary.coreFiles) : formatNumber(catalog?.summary.files)}</b></button>
              {CATEGORIES.map((category) => (
                <button className={activeCategory === category.id ? "active" : ""} key={category.id} type="button" onClick={() => updateCategory(category.id)}><span className="nav-symbol">{category.short}</span>{category.label}<b>{formatNumber(scope === "core" ? catalog?.categories[category.id]?.coreFiles : catalog?.categories[category.id]?.files)}</b></button>
              ))}
            </div>
            <div className="sidebar-section folder-list">
              <span className="sidebar-label">一级目录 / 根文件</span>
              <button className={activeTop === "all" ? "active" : ""} type="button" onClick={() => updateTop("all")}><span className="folder-dot" />全部位置</button>
              {topEntries.map(([name, stats]) => (
                <button className={activeTop === name ? "active" : ""} key={name} type="button" onClick={() => updateTop(name)} title={name}><span className="folder-dot" /><span className="folder-name">{name}</span><b>{formatNumber(scope === "core" ? stats.coreFiles : stats.files)}</b></button>
              ))}
            </div>
          </aside>}

          <div className="file-browser">
            {hasSource && <div className="file-toolbar">
              <div aria-live="polite"><strong>{formatNumber(filteredFiles.length)}</strong> 个结果{scope === "core" && <span> · 已折叠技术文件</span>}</div>
              <div className="toolbar-controls">
                <label>类型<select value={activeType} onChange={(event) => updateType(event.target.value)}>{Object.entries(TYPE_LABELS).map(([id, label]) => <option key={id} value={id}>{label}</option>)}</select></label>
                <label>排序<select value={sortBy} onChange={(event) => updateSort(event.target.value as "recent" | "name" | "size")}><option value="recent">最近更新</option><option value="name">名称</option><option value="size">文件大小</option></select></label>
              </div>
            </div>}

            {loadError && <div className="empty-state"><span>!</span><h3>文件索引暂时不可用</h3><p>{loadError}</p></div>}
            {!catalog && !loadError && <div className="loading-state"><span className="loading-dot" /><strong>正在载入本地档案索引…</strong><p>源目录保持只读。</p></div>}
            {catalog && !hasSource && !loadError && (
              <div className="empty-state unselected-index-state"><span>+</span><h3>尚未选择索引目录</h3><p>请在桌面管理器的“文件索引”页面选择目录；完成后这里会自动更新。</p></div>
            )}
            {catalog && hasSource && !filteredFiles.length && (
              <div className="empty-state"><span>⌕</span><h3>没有找到匹配文件</h3><p>试试更短的关键词，或切换到“显示全部”。</p><button type="button" onClick={clearFilters}>清除全部筛选</button></div>
            )}

            {!!visibleFiles.length && (
              <div className="file-table-wrap">
                <table className="file-table">
                  <thead><tr><th>文件</th><th>分类</th><th>大小</th><th>修改时间</th><th><span className="visually-hidden">操作</span></th></tr></thead>
                  <tbody>
                    {visibleFiles.map((file) => (
                      <tr className={selected?.p === file.p ? "selected" : ""} key={file.p}>
                        <td>
                          <button className="file-main" type="button" onClick={() => setSelected(file)}>
                            <span className={`type-icon type-${file.t}`}>{TYPE_MARKS[file.t] ?? "FILE"}</span>
                            <span><strong title={file.n}><Highlight text={file.n} query={deferredQuery} /></strong><small title={file.p}><Highlight text={file.p.includes("/") ? file.p.slice(0, file.p.lastIndexOf("/")) : "根目录"} query={deferredQuery} /></small></span>
                          </button>
                        </td>
                        <td><span className={`category-pill category-${file.c}`}>{categoryMeta(file.c).label}</span>{file.x ? <small className="technical-label">技术文件</small> : null}</td>
                        <td>{formatBytes(file.s)}</td>
                        <td>{formatDate(file.m)}</td>
                        <td><button className="row-action" type="button" onClick={() => setSelected(file)} aria-label={`预览 ${file.n}`}>→</button></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {hasSource && filteredFiles.length > PAGE_SIZE && (
              <nav className="pagination" aria-label="文件列表分页">
                <button type="button" disabled={page === 1} onClick={() => setPage((value) => Math.max(1, value - 1))}>← 上一页</button>
                <span>第 <strong>{page}</strong> / {totalPages} 页</span>
                <button type="button" disabled={page === totalPages} onClick={() => setPage((value) => Math.min(totalPages, value + 1))}>下一页 →</button>
              </nav>
            )}
          </div>

          {selected && catalog && hasSource && <PreviewPane file={selected} root={catalog.source.root} onClose={() => setSelected(null)} />}
        </div>
      </section>

      <section className="about-section" id="about">
        <div><span className="eyebrow light">READ-ONLY BY DESIGN</span><h2>展示，不改变。</h2></div>
        <p>门户仅扫描文件名、路径、大小与修改时间，并按需读取安全预览。索引、缓存与界面文件全部保存在独立门户目录中，所选源目录不会被写入。</p>
        <dl><div><dt>源目录</dt><dd>{sourceLabel}</dd></div><div><dt>索引生成</dt><dd>{hasSource ? formatDate(catalog?.generatedAt, true) : "—"}</dd></div><div><dt>最近作品更新</dt><dd>{latestCore ? formatDate(latestCore.m, true) : "—"}</dd></div></dl>
      </section>

      <footer>
        <div className="brand footer-brand"><span className="brand-mark">本</span><span><strong>本地文件展示门户</strong><small>LOCAL FILE DISPLAY PORTAL · v1.0.0</small></span></div>
        <p>为本地展示而整理 · 只读访问 · 不上传源文件</p>
        <a href="#top">回到顶部 ↑</a>
      </footer>
    </main>
  );
}
