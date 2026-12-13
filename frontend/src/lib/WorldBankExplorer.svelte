<script>
  import { onMount } from 'svelte';

  const API_BASE = import.meta.env.VITE_API_URL || 'http://localhost:5080';

  const INDICATORS = [
    { code: 'NY.GDP.MKTP.CD', label: 'PIB total', unit: 'USD', kind: 'currency' },
    { code: 'NY.GDP.PCAP.CD', label: 'PIB per cápita', unit: 'USD', kind: 'currency' },
    { code: 'SP.POP.TOTL', label: 'Población total', unit: 'hab.', kind: 'number' },
    { code: 'SP.DYN.LE00.IN', label: 'Esperanza de vida', unit: 'años', kind: 'years' }
  ];

  let mode = 'serie';
  let selectedIndicator = INDICATORS[0].code;
  let selectedCountry = 'DOM';
  let includeAggregates = false;
  let rankingYear = new Date().getUTCFullYear() - 1;
  let rankingTop = 10;

  let apiHealthy = false;
  let checkingHealth = true;
  let countries = [];
  let seriesData = [];
  let rankingData = [];
  let runsData = [];
  let loading = false;
  let errorMsg = '';
  let feedbackMsg = '';
  let showDetails = false;
  let showPipelineStatus = false;

  $: currentInd = INDICATORS.find((i) => i.code === selectedIndicator) || INDICATORS[0];
  $: activeCountryObj = countries.find((c) => c.codigoIso3 === selectedCountry);

  $: seriesInsight = (() => {
    const valid = seriesData.filter((d) => d.valor !== null && d.valor !== undefined);
    if (valid.length < 2) return null;
    const first = valid[0];
    const last = valid[valid.length - 1];
    const diff = Number(last.valor) - Number(first.valor);
    const pct = Number(first.valor) !== 0 ? ((diff / Math.abs(Number(first.valor))) * 100) : 0;
    const direction = diff > 0 ? '↑' : diff < 0 ? '↓' : '→';
    const tone = diff > 0 ? 'good' : diff < 0 ? 'warn' : 'neutral';
    const verdict =
      diff > 0
        ? `Tendencia al alza (${direction} ${Math.abs(pct).toFixed(1)}% desde ${first.anio})`
        : diff < 0
        ? `Tendencia a la baja (${direction} ${Math.abs(pct).toFixed(1)}% desde ${first.anio})`
        : `Sin variación neta desde ${first.anio}`;
    return { first, last, pct, direction, tone, verdict };
  })();

  $: latestRun = runsData.length > 0 ? runsData[0] : null;

  function formatVal(val, kind = currentInd.kind) {
    if (val === null || val === undefined || Number.isNaN(Number(val))) return '—';
    const n = Number(val);
    if (kind === 'currency') {
      return new Intl.NumberFormat('es-DO', {
        style: 'currency',
        currency: 'USD',
        notation: Math.abs(n) >= 1e9 ? 'compact' : 'standard',
        maximumFractionDigits: 1
      }).format(n);
    }
    if (kind === 'years') return `${n.toFixed(1)} años`;
    return new Intl.NumberFormat('es-DO', {
      notation: Math.abs(n) >= 1e6 ? 'compact' : 'standard',
      maximumFractionDigits: 1
    }).format(n);
  }

  function pulseFeedback(msg) {
    feedbackMsg = msg;
    setTimeout(() => { if (feedbackMsg === msg) feedbackMsg = ''; }, 1800);
  }

  async function fetchJson(url) {
    const res = await fetch(url);
    if (!res.ok) {
      let detail = `HTTP ${res.status}`;
      try {
        const body = await res.json();
        if (body && body.mensaje) detail = body.mensaje;
      } catch (_) {}
      throw new Error(detail);
    }
    return res.json();
  }

  async function checkHealth() {
    checkingHealth = true;
    try { await fetchJson(`${API_BASE}/salud`); apiHealthy = true; }
    catch (_) { apiHealthy = false; }
    finally { checkingHealth = false; }
  }

  async function loadCountries() {
    const list = await fetchJson(`${API_BASE}/api/paises?incluirAgregados=${includeAggregates}`);
    countries = Array.isArray(list) ? list : [];
    if (countries.length > 0 && !countries.some((c) => c.codigoIso3 === selectedCountry)) {
      selectedCountry = countries.some((c) => c.codigoIso3 === 'DOM') ? 'DOM' : countries[0].codigoIso3;
    }
  }

  async function loadRuns() {
    try {
      const runs = await fetchJson(`${API_BASE}/api/corridas?cantidad=5`);
      runsData = Array.isArray(runs) ? runs : [];
    } catch (_) { runsData = []; }
  }

  async function loadDecisionView() {
    loading = true;
    errorMsg = '';
    const t0 = performance.now();
    try {
      if (mode === 'serie') {
        seriesData = await fetchJson(
          `${API_BASE}/api/indicadores/${encodeURIComponent(selectedIndicator)}/serie/${encodeURIComponent(selectedCountry)}`
        );
      } else {
        rankingData = await fetchJson(
          `${API_BASE}/api/indicadores/${encodeURIComponent(selectedIndicator)}/ranking?anio=${rankingYear}&top=${rankingTop}`
        );
      }
      pulseFeedback(`Actualizado · ${Math.round(performance.now() - t0)} ms`);
    } catch (err) {
      errorMsg = err.message || 'No se pudo cargar la información.';
      if (mode === 'serie') seriesData = []; else rankingData = [];
    } finally {
      loading = false;
    }
  }

  function setMode(nextMode) {
    if (mode === nextMode) return;
    mode = nextMode;
    loadDecisionView();
  }

  function onFilterChange() { loadDecisionView(); }

  async function onToggleAggregates() {
    await loadCountries();
    loadDecisionView();
  }

  function buildPolyline(rows) {
    const valid = rows
      .map((r, idx) => ({ idx, anio: r.anio, valor: r.valor === null ? null : Number(r.valor) }))
      .filter((r) => r.valor !== null && !Number.isNaN(r.valor));
    if (valid.length === 0) return { points: '', dots: [], min: 0, max: 0 };
    const w = 640, h = 160, padX = 12, padY = 18;
    const vals = valid.map((v) => v.valor);
    const min = Math.min(...vals), max = Math.max(...vals);
    const span = max - min || 1;
    const total = Math.max(1, rows.length - 1);
    const dots = valid.map((d) => {
      const x = padX + (d.idx / total) * (w - padX * 2);
      const y = padY + (1 - (d.valor - min) / span) * (h - padY * 2);
      return { x, y, anio: d.anio, valor: d.valor };
    });
    return {
      points: dots.map((d) => `${d.x.toFixed(1)},${d.y.toFixed(1)}`).join(' '),
      dots, min, max
    };
  }

  $: chart = buildPolyline(seriesData);

  onMount(async () => {
    await checkHealth();
    await Promise.all([loadCountries(), loadRuns()]);
    await loadDecisionView();
  });
</script>

<div class="wb-shell">
  <header class="wb-top">
    <div>
      <p class="wb-eyebrow">Banco Mundial · Observatorio</p>
      <h1 class="wb-title">
        {#if mode === 'serie'}
          ¿Cómo ha evolucionado {currentInd.label.toLowerCase()} en {activeCountryObj ? activeCountryObj.nombre : selectedCountry}?
        {:else}
          ¿Quién lidera {currentInd.label.toLowerCase()} en {rankingYear}?
        {/if}
      </h1>
    </div>
    <div class="wb-status-group">
      {#if feedbackMsg}
        <span class="wb-toast" role="status">{feedbackMsg}</span>
      {/if}
      <button
        type="button"
        class="wb-pill"
        class:is-ok={apiHealthy}
        class:is-down={!checkingHealth && !apiHealthy}
        onclick={() => { showPipelineStatus = !showPipelineStatus; if (showPipelineStatus) loadRuns(); }}
      >
        <span class="wb-dot"></span>
        {checkingHealth ? 'Verificando…' : apiHealthy ? 'Datos activos' : 'Sin conexión'}
      </button>
    </div>
  </header>

  {#if showPipelineStatus}
    <section class="wb-drawer" aria-label="Estado de ingesta">
      <div class="wb-drawer-head">
        <span>Última corrida ELT</span>
        <button type="button" class="wb-link-btn" onclick={() => (showPipelineStatus = false)}>Ocultar</button>
      </div>
      {#if latestRun}
        <p class="wb-drawer-line">
          Estado: <strong>{latestRun.estado}</strong> ·
          Cargadas: <strong>{Number(latestRun.filasCargadas || 0).toLocaleString('es-DO')}</strong> ·
          Nulos descartados: <strong>{Number(latestRun.filasConNulos || 0).toLocaleString('es-DO')}</strong>
          {#if latestRun.duracionSegundos != null}
            · Duración: <strong>{latestRun.duracionSegundos}s</strong>
          {/if}
        </p>
      {:else}
        <p class="wb-drawer-line">Sin registros de corrida disponibles.</p>
      {/if}
    </section>
  {/if}

  <nav class="wb-mode-bar" aria-label="Tipo de decisión">
    <button type="button" class="wb-mode-btn" class:is-active={mode === 'serie'} onclick={() => setMode('serie')}>
      Trayectoria por país
    </button>
    <button type="button" class="wb-mode-btn" class:is-active={mode === 'ranking'} onclick={() => setMode('ranking')}>
      Comparativa anual
    </button>
  </nav>

  <section class="wb-controls" aria-label="Selección">
    <label class="wb-field">
      <span>Indicador</span>
      <select bind:value={selectedIndicator} onchange={onFilterChange}>
        {#each INDICATORS as ind}
          <option value={ind.code}>{ind.label}</option>
        {/each}
      </select>
    </label>

    {#if mode === 'serie'}
      <label class="wb-field wb-field--grow">
        <span>País</span>
        <select bind:value={selectedCountry} onchange={onFilterChange}>
          {#each countries as c}
            <option value={c.codigoIso3}>
              {c.nombre} ({c.codigoIso3}){c.esAgregado ? ' · Agregado' : ''}
            </option>
          {/each}
        </select>
      </label>
      <label class="wb-check">
        <input type="checkbox" bind:checked={includeAggregates} onchange={onToggleAggregates} />
        <span>Incluir regiones</span>
      </label>
    {:else}
      <label class="wb-field">
        <span>Año</span>
        <input type="number" min="1960" max={new Date().getUTCFullYear()} bind:value={rankingYear} onchange={onFilterChange} />
      </label>
      <label class="wb-field">
        <span>Cantidad</span>
        <select bind:value={rankingTop} onchange={onFilterChange}>
          <option value={5}>Top 5</option>
          <option value={10}>Top 10</option>
          <option value={20}>Top 20</option>
          <option value={50}>Top 50</option>
        </select>
      </label>
    {/if}
  </section>

  <main class="wb-stage">
    {#if loading}
      <div class="wb-state">
        <div class="wb-spinner"></div>
        <span>Consultando indicadores…</span>
      </div>
    {:else if errorMsg}
      <div class="wb-state wb-state--error">
        <span>{errorMsg}</span>
        <button type="button" class="wb-retry" onclick={loadDecisionView}>Reintentar</button>
      </div>
    {:else if mode === 'serie'}
      {#if seriesInsight}
        <div class="wb-hero">
          <div class="wb-hero-metric">
            <span class="wb-hero-label">Último registro ({seriesInsight.last.anio})</span>
            <strong class="wb-hero-value">{formatVal(seriesInsight.last.valor)}</strong>
          </div>
          <div class="wb-hero-verdict tone-{seriesInsight.tone}">
            <span>{seriesInsight.verdict}</span>
          </div>
        </div>

        <div class="wb-chart-box">
          <svg viewBox="0 0 640 160" role="img" aria-label="Evolución histórica">
            {#if chart.points}
              <polyline class="wb-line" points={chart.points} />
              {#each chart.dots as d}
                <circle class="wb-dot-pt" cx={d.x} cy={d.y} r="3">
                  <title>{d.anio}: {formatVal(d.valor)}</title>
                </circle>
              {/each}
            {/if}
          </svg>
          <div class="wb-axis-foot">
            <span>{seriesInsight.first.anio} ({formatVal(seriesInsight.first.valor)})</span>
            <span>{seriesInsight.last.anio} ({formatVal(seriesInsight.last.valor)})</span>
          </div>
        </div>

        <button type="button" class="wb-detail-toggle" onclick={() => (showDetails = !showDetails)}>
          {showDetails ? 'Ocultar serie año a año' : `Ver serie completa (${seriesData.length} años)`}
        </button>

        {#if showDetails}
          <div class="wb-table-wrap">
            <table>
              <thead><tr><th>Año</th><th>{currentInd.label}</th></tr></thead>
              <tbody>
                {#each seriesData as row}
                  <tr><td>{row.anio}</td><td>{formatVal(row.valor)}</td></tr>
                {/each}
              </tbody>
            </table>
          </div>
        {/if}
      {:else}
        <div class="wb-state">
          <span>No hay suficientes datos históricos para esta combinación.</span>
        </div>
      {/if}
    {:else}
      {#if rankingData.length > 0}
        {@const topVal = Number(rankingData[0].valor) || 1}
        <div class="wb-rank-list">
          {#each rankingData as item, idx}
            {@const pct = Math.max(4, Math.min(100, (Number(item.valor) / topVal) * 100))}
            <div class="wb-rank-row">
              <div class="wb-rank-meta">
                <span class="wb-rank-pos">#{idx + 1}</span>
                <span class="wb-rank-name">{item.nombre}</span>
                <span class="wb-rank-val">{formatVal(item.valor)}</span>
              </div>
              <div class="wb-rank-track"><div class="wb-rank-fill" style="width: {pct}%"></div></div>
            </div>
          {/each}
        </div>
      {:else}
        <div class="wb-state">
          <span>Sin resultados de ranking para {rankingYear}.</span>
        </div>
      {/if}
    {/if}
  </main>
</div>

<style>
  :global(body) { margin: 0; background: #0c0f14; }

  .wb-shell {
    --bg: #0c0f14;
    --surface: #131820;
    --surface-2: #19202b;
    --border: #242d3d;
    --text: #eef2f7;
    --muted: #93a0b4;
    --accent: #38bdf8;
    --good: #34d399;
    --warn: #f59e0b;
    --bad: #f87171;
    --radius: 12px;
    --font: system-ui, -apple-system, 'Segoe UI', Roboto, sans-serif;
    --mono: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;

    max-width: 780px;
    margin: 0 auto;
    padding: 32px 20px 56px;
    background: var(--bg);
    color: var(--text);
    font-family: var(--font);
    min-height: 100vh;
    box-sizing: border-box;
  }

  .wb-shell * { box-sizing: border-box; }

  .wb-top { display: flex; justify-content: space-between; align-items: flex-start; gap: 16px; margin-bottom: 20px; }
  .wb-eyebrow { margin: 0 0 6px; font-size: 11.5px; letter-spacing: 0.06em; text-transform: uppercase; color: var(--muted); }
  .wb-title { margin: 0; font-size: 20px; font-weight: 650; line-height: 1.25; }
  .wb-status-group { display: flex; align-items: center; gap: 8px; flex-shrink: 0; }
  .wb-toast { font-size: 12px; color: var(--good); background: rgba(52, 211, 153, 0.1); border: 1px solid rgba(52, 211, 153, 0.28); padding: 5px 10px; border-radius: 999px; }
  .wb-pill { display: inline-flex; align-items: center; gap: 7px; background: var(--surface); border: 1px solid var(--border); color: var(--muted); font-size: 12px; padding: 6px 11px; border-radius: 999px; cursor: pointer; }
  .wb-pill:hover { color: var(--text); }
  .wb-dot { width: 7px; height: 7px; border-radius: 50%; background: var(--muted); }
  .wb-pill.is-ok .wb-dot { background: var(--good); }
  .wb-pill.is-down .wb-dot { background: var(--bad); }

  .wb-drawer { background: var(--surface); border: 1px solid var(--border); border-radius: var(--radius); padding: 12px 16px; margin-bottom: 18px; font-size: 12.5px; }
  .wb-drawer-head { display: flex; justify-content: space-between; align-items: center; color: var(--muted); margin-bottom: 6px; }
  .wb-drawer-line { margin: 0; color: var(--text); }
  .wb-link-btn { background: none; border: none; color: var(--accent); font-size: 12px; cursor: pointer; padding: 0; }

  .wb-mode-bar { display: inline-flex; background: var(--surface); border: 1px solid var(--border); border-radius: 10px; padding: 4px; gap: 4px; margin-bottom: 16px; }
  .wb-mode-btn { background: transparent; border: none; color: var(--muted); font-size: 13px; font-weight: 550; padding: 8px 14px; border-radius: 7px; cursor: pointer; }
  .wb-mode-btn.is-active { background: var(--surface-2); color: var(--text); }

  .wb-controls { display: flex; flex-wrap: wrap; align-items: flex-end; gap: 12px; background: var(--surface); border: 1px solid var(--border); border-radius: var(--radius); padding: 14px 16px; margin-bottom: 18px; }
  .wb-field { display: flex; flex-direction: column; gap: 5px; min-width: 160px; }
  .wb-field--grow { flex: 1 1 220px; }
  .wb-field span { font-size: 11.5px; color: var(--muted); }
  .wb-field select, .wb-field input { background: var(--bg); border: 1px solid var(--border); color: var(--text); border-radius: 8px; padding: 8px 10px; font-size: 13px; font-family: inherit; }
  .wb-check { display: inline-flex; align-items: center; gap: 7px; font-size: 12.5px; color: var(--muted); padding-bottom: 8px; cursor: pointer; }

  .wb-stage { background: var(--surface); border: 1px solid var(--border); border-radius: var(--radius); padding: 20px; }

  .wb-hero { display: flex; justify-content: space-between; align-items: center; flex-wrap: wrap; gap: 12px; margin-bottom: 16px; }
  .wb-hero-label { display: block; font-size: 12px; color: var(--muted); margin-bottom: 2px; }
  .wb-hero-value { font-size: 28px; font-weight: 700; letter-spacing: -0.02em; }
  .wb-hero-verdict { font-size: 13px; font-weight: 600; padding: 7px 12px; border-radius: 8px; background: var(--surface-2); }
  .wb-hero-verdict.tone-good { color: var(--good); background: rgba(52, 211, 153, 0.1); }
  .wb-hero-verdict.tone-warn { color: var(--warn); background: rgba(245, 158, 11, 0.12); }

  .wb-chart-box { background: var(--bg); border: 1px solid var(--border); border-radius: 10px; padding: 12px; }
  .wb-chart-box svg { width: 100%; height: auto; display: block; }
  .wb-line { fill: none; stroke: var(--accent); stroke-width: 2.5; }
  .wb-dot-pt { fill: var(--accent); }
  .wb-axis-foot { display: flex; justify-content: space-between; font-size: 11.5px; color: var(--muted); margin-top: 8px; font-family: var(--mono); }

  .wb-detail-toggle { margin-top: 14px; background: none; border: none; color: var(--muted); font-size: 12.5px; text-decoration: underline; cursor: pointer; padding: 0; }
  .wb-detail-toggle:hover { color: var(--text); }

  .wb-table-wrap { margin-top: 12px; max-height: 280px; overflow: auto; border: 1px solid var(--border); border-radius: 8px; }
  table { width: 100%; border-collapse: collapse; font-size: 12px; font-family: var(--mono); }
  th, td { padding: 8px 12px; text-align: left; border-bottom: 1px solid var(--border); }
  th { color: var(--muted); background: var(--bg); position: sticky; top: 0; }

  .wb-rank-list { display: flex; flex-direction: column; gap: 12px; }
  .wb-rank-meta { display: flex; align-items: baseline; gap: 10px; margin-bottom: 5px; font-size: 13px; }
  .wb-rank-pos { color: var(--muted); font-family: var(--mono); font-size: 12px; }
  .wb-rank-name { font-weight: 600; flex: 1; }
  .wb-rank-val { font-family: var(--mono); font-weight: 650; color: var(--accent); }
  .wb-rank-track { height: 6px; background: var(--bg); border-radius: 999px; overflow: hidden; }
  .wb-rank-fill { height: 100%; background: var(--accent); border-radius: 999px; }

  .wb-state { padding: 36px 16px; text-align: center; color: var(--muted); font-size: 13px; display: flex; flex-direction: column; align-items: center; gap: 12px; }
  .wb-state--error { color: var(--bad); }
  .wb-spinner { width: 20px; height: 20px; border: 2px solid var(--border); border-top-color: var(--accent); border-radius: 50%; animation: wb-spin 0.8s linear infinite; }
  .wb-retry { background: var(--accent); color: #06121a; border: none; border-radius: 7px; padding: 7px 14px; font-size: 12.5px; font-weight: 650; cursor: pointer; }
  @keyframes wb-spin { to { transform: rotate(360deg); } }
</style>
