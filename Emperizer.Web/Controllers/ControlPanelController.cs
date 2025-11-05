using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;
namespace Emperizer.Web.Controllers
{
    [ApiController]
    public class ControlPanelController : ControllerBase
    {
        // GET /controlpanel  (read-only UI backed by existing APIs)
        [HttpGet]
        [Route("controlpanel")]
        public ContentResult ControlPanel()
        {
            // Verbatim string; content uses ONLY single quotes or doubled quotes where needed.
            var html = @"
<!doctype html>
<html lang='en'>
<head>
<meta charset='utf-8' />
<meta name='viewport' content='width=device-width, initial-scale=1' />
<title>Emperizer — Control Panel (read-only)</title>
<style>
:root { font-family: system-ui, -apple-system, Segoe UI, Roboto, Arial, sans-serif; }
body { margin: 24px; }
h1 { font-size: 20px; margin: 0 0 12px; }
.row { display: flex; gap: 12px; align-items: center; margin-bottom: 12px; flex-wrap: wrap; }
input, button, select, label { font-size: 14px; }
input, button, select { padding: 6px 8px; }
label > input[type='checkbox'] { margin-right: 6px; vertical-align: middle; }

.tabs { display:flex; gap:8px; margin: 8px 0 16px; }
.tab { padding:6px 10px; border:1px solid #ddd; border-radius:6px; background:#f7f7f7; cursor:pointer; }
.tab.active { background:#e9f0ff; border-color:#cfe0ff; }
.hidden { display:none !important; }

table { border-collapse: collapse; width: 100%; margin-top: 12px; }
th, td { border: 1px solid #ddd; padding: 6px 8px; font-size: 13px; }
th { background: #f7f7f7; text-align: left; user-select: none; cursor: pointer; }
th[role='button'] { position: relative; padding-right: 18px; }
th .arrow { position: absolute; right: 6px; top: 50%; transform: translateY(-50%); font-size: 11px; color:#666; }
.mono { font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; }
.tag { padding: 2px 6px; border-radius: 10px; font-size: 12px; background:#eef; }
.flex { display:flex; gap:8px; align-items:center; }
#status { font-size: 12px; color: #666; }
.actions { display:flex; gap:6px; align-items:center; }
.muted { color:#888; font-size:12px; }
.newrow td { background: #fff8e1; }
.nowrap { white-space: nowrap; }

/* Footer health strip */
footer { margin-top: 14px; font-size: 12px; color:#666; display:flex; gap:16px; align-items:center; }
footer .dot { width:8px; height:8px; border-radius:50%; background:#5cb85c; display:inline-block; margin-right:6px; }
footer .err { background:#d9534f; }
#footerText { white-space: nowrap; }
#footerCounts { white-space: nowrap; }
#footerClock { white-space: nowrap; }

/* Modal (detail card) */
#modal-bg { position: fixed; inset: 0; background: rgba(0,0,0,.35); display:none; }
#modal { position: fixed; left: 50%; top: 10%; transform: translateX(-50%); width: min(920px, 92vw); max-height: 80vh; background: #fff; border: 1px solid #cfd8dc; border-radius: 10px; box-shadow: 0 10px 30px rgba(0,0,0,.2); display:none; }
#modal header { display:flex; justify-content: space-between; align-items:center; padding: 10px 12px; border-bottom:1px solid #eee; }
#modal header h2 { font-size: 16px; margin:0; }
#modal header .mono { font-size:12px; color:#666; }
#modal .content { padding: 12px; overflow:auto; max-height: calc(80vh - 56px); }
#modal pre { margin:0; font-size: 12px; background:#f7f9fb; border:1px solid #e3e8ee; border-radius: 8px; padding: 12px; }
#modal .btns { display:flex; gap:8px; align-items:center; }
#modal .btns button { padding:6px 8px; font-size: 12px; }
kbd { background:#eee; border:1px solid #ddd; border-bottom-color:#ccc; border-radius:4px; padding:1px 4px; font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 11px; }
.toast{
  position:fixed; right:16px; bottom:16px; padding:10px 14px; border-radius:10px;
  background:#333; color:#fff; opacity:.95; box-shadow:0 2px 10px rgba(0,0,0,.2); font-size:13px;
}
.toast.hide{ display:none; }
</style>
</head>
<body>

<h1>Emperizer — Control Panel <small class='mono'>(read-only)</small></h1>

<div class='tabs'>
  <button id='tab-instruments' class='tab active' data-view='instruments'>Instruments</button>
  <button id='tab-trades' class='tab' data-view='trades'>Trades</button>
</div>

<div class='row'>
  <label>Symbol filter (prefix):</label>
  <input id='q' placeholder='e.g. AUD' />
  <label>Page size:</label>
  <select id='ps'>
    <option>10</option><option selected>25</option><option>50</option><option>100</option>
  </select>
  <button id='refresh'>Refresh</button>

  <div class='actions'>
    <button id='prev' title='Alt-,'>Prev</button>
    <button id='next' title='Alt-.'>Next</button>
    <span class='muted'>(Alt-, / Alt-.)</span>
  </div>

  <div class='actions'>
    <label><input id='auto' type='checkbox' />Auto-refresh (30s)</label>
    <button id='csv'>Download CSV</button>
    <button id='btnCopyLink' class='btn'>Copy link</button>
    <a id='lnkApi' href='#' class='muted' style='margin-left:8px; display:none;'>Open API JSON</a>
    <span id='countdown' class='muted'></span>
  </div>

  <span id='status'></span>
</div>

<!-- Instruments grid -->
<table id='grid-instruments'>
  <thead>
    <tr>
  <th data-key='symbol'      role='button' aria-sort='none'>Symbol <span class='arrow'></span></th>
  <th data-key='createdAt'   role='button' aria-sort='none' class='mono'>Latest <span class='arrow'></span></th>
  <th data-key='direction'   role='button' aria-sort='none'>Dir <span class='arrow'></span></th>
  <th data-key='state'       role='button' aria-sort='none'>State <span class='arrow'></span></th>
  <th data-key='alertPrice'  role='button' aria-sort='none' class='mono'>Alert <span class='arrow'></span></th>
  <th data-key='targetPrice' role='button' aria-sort='none' class='mono'>Target <span class='arrow'></span></th>
  <th data-key='phantomStop' role='button' aria-sort='none' class='mono'>P-Stop <span class='arrow'></span></th>
  <th data-key='counts'      role='button' aria-sort='none'>Counts (N/T/A/X) <span class='arrow'></span></th>
  <th>Links</th>
</tr>
  </thead>
  <tbody></tbody>
</table>

<!-- Trades grid -->
<table id='grid-trades' class='hidden'>
  <thead>
    <tr>
      <th data-key='symbol'    role='button' aria-sort='none'>Symbol <span class='arrow'></span></th>
      <th data-key='ts'        role='button' aria-sort='none' class='mono'>Time <span class='arrow'></span></th>
      <th data-key='side'      role='button' aria-sort='none'>Side <span class='arrow'></span></th>
      <th data-key='state'     role='button' aria-sort='none'>State <span class='arrow'></span></th>
      <th data-key='price'     role='button' aria-sort='none' class='mono'>Price <span class='arrow'></span></th>
      <th data-key='exitPrice' role='button' aria-sort='none' class='mono'>Exit Price <span class='arrow'></span></th>
      <th data-key='exitReason'role='button' aria-sort='none'>Exit Reason <span class='arrow'></span></th>
      <th data-key='exitedAt'  role='button' aria-sort='none' class='mono'>Exited At <span class='arrow'></span></th>
    </tr>
  </thead>
  <tbody></tbody>
</table>

<!-- Modal for JSON details -->
<div id='modal-bg'></div>
<div id='modal' role='dialog' aria-modal='true' aria-labelledby='modal-title'>
  <header>
    <h2 id='modal-title'>Latest JSON</h2>
    <div class='btns'>
      <button id='btn-copy' title='Copy JSON to clipboard'>Copy</button>
      <button id='btn-open' title='Open in new tab (same URL)'>Open</button>
      <button id='btn-close' title='Close (Esc)'>Close <kbd>Esc</kbd></button>
    </div>
  </header>
  <div class='content'>
    <pre id='modal-pre' class='mono'>{ }</pre>
  </div>
</div>

<!-- Footer health strip -->
<footer>
  <span id='footerLight' class='dot'></span>
  <span id='footerText'>Server OK</span>
  <span id='footerCounts' class='muted'>—</span>
  <span id='footerClock' class='muted'>—</span>
</footer>

<div id='toast' class='toast hide' role='status' aria-live='polite' aria-atomic='true'>Copied link to clipboard</div>
<script src='/js/util.legacy.js'></script>
<script src='/js/util.js'></script>
<script>
(async function(){
const $ = (sel)=>document.querySelector(sel);
const $$ = (sel)=>Array.from(document.querySelectorAll(sel));

const elQ = $('#q');
const elPs = $('#ps');
const elStatus = $('#status');
const btnRefresh = $('#refresh');
const btnPrev = $('#prev');
const btnNext = $('#next');
const chkAuto = $('#auto');
const btnCsv = $('#csv');
const elCountdown = document.querySelector('#countdown');
const btnCopyLink = document.getElementById('btnCopyLink');
const tabInstruments = $('#tab-instruments');
const tabTrades = $('#tab-trades');
const gridInstruments = $('#grid-instruments');
const gridTrades = $('#grid-trades');

// Modal elements
const modalBg = $('#modal-bg');
const modal = $('#modal');
const modalPre = $('#modal-pre');
const btnClose = $('#btn-close');
const btnCopy = $('#btn-copy');
const btnOpen = $('#btn-open');

// Footer elements
const footerLight = $('#footerLight');
const footerText  = $('#footerText');
const footerCounts= $('#footerCounts');
const footerClock = $('#footerClock');

let currentPage = 1;
let lastTotal = 0;
let sortKey = 'symbol';   // default per-view, overridden by prefs or tab
let sortDir = 'asc';      // 'asc' | 'desc'
let timer = null;
const REFRESH_MS = 30000;

// ---------- Persistence (localStorage) ----------
const LSKEY = 'emperizer.cp.v1';
function loadPrefs(){ try { return JSON.parse(localStorage.getItem(LSKEY) || '{}'); } catch { return {}; } }
function savePrefs(p){ try { localStorage.setItem(LSKEY, JSON.stringify(p)); } catch {} }
let prefs = loadPrefs();

// ---------- Countdown ----------
let countdownTimer = null;
let countdownLeft = 0;
function startCountdown(ms){ stopCountdown(); countdownLeft = Math.round(ms/1000); tickCountdown(); countdownTimer = setInterval(()=>{ countdownLeft -= 1; if (countdownLeft <= 0) { stopCountdown(); return; } tickCountdown(); }, 1000); }
function stopCountdown(){ if (countdownTimer) { clearInterval(countdownTimer); countdownTimer = null; } elCountdown.textContent = ''; }
function tickCountdown(){ elCountdown.textContent = `refresh in ${countdownLeft}s`; }

let currentView = 'instruments'; // 'instruments' | 'trades'

// last rendered rows for CSV (per view)
let lastItemsInstruments = [];
let lastItemsTrades = [];

// ---------- Utilities ----------
function totalPages() {
  const size = Number(elPs.value || 25);
  return Math.max(1, Math.ceil((lastTotal || 0) / size));
}
function coerce(v){ if (v===undefined || v===null) return ''; return v; }
// simple debounce to avoid spamming history on rapid clicks
function debounce(fn, ms = 150){
  let t;
  return (...a) => { clearTimeout(t); t = setTimeout(() => fn(...a), ms); };
}

function showToast(msg, ms = 1000){
  const t = document.getElementById('toast');
  if(!t) return;
  t.textContent = msg;
  t.classList.remove('hide');
  setTimeout(() => t.classList.add('hide'), ms);
}

// Health strip fetch
async function refreshHealth(){
  try{
    const res = await fetch('/api/health/summary', { headers: { 'Accept':'application/json' }});
    if(!res.ok){ footerLight.classList.add('err'); footerText.textContent = 'Server error ' + res.status; return; }
    const data = await res.json();
    footerLight.classList.remove('err');
    footerText.textContent = 'Server OK';
    if (data && data.counts){
      const c = data.counts;
      footerCounts.textContent = `Instruments: ${c.instruments ?? 0} • Alerts: ${c.alerts ?? 0} • UIStates: ${c.uiStates ?? 0}`;
    }
    if (data && data.serverTimeUtc){
      footerClock.textContent = `UTC: ${data.serverTimeUtc}`;
    }
  }catch(e){
    footerLight.classList.add('err');
    footerText.textContent = 'Network error';
  }
}

function compareInstruments(a,b){
  let va, vb;
  if (sortKey === 'counts') {
    const ta = [a.counts?.new||0, a.counts?.tracking||0, a.counts?.active||0, a.counts?.exited||0];
    const tb = [b.counts?.new||0, b.counts?.tracking||0, b.counts?.active||0, b.counts?.exited||0];
    for (let i=0;i<4;i++){ if (ta[i] !== tb[i]) return (ta[i] - tb[i]) * (sortDir==='asc'?1:-1); }
    va = a.symbol; vb = b.symbol;
    return (va>vb?1:va<vb?-1:0)*(sortDir==='asc'?1:-1);
  }
  if (sortKey === 'createdAt') { va = a.latest?.createdAt || ''; vb = b.latest?.createdAt || ''; }
  else if (sortKey === 'direction') { va = a.latest?.direction || ''; vb = b.latest?.direction || ''; }
  else if (sortKey === 'state') { va = a.latest?.state || ''; vb = b.latest?.state || ''; }
  else if (sortKey === 'alertPrice') { va = Number(a.latest?.alertPrice ?? NaN); vb = Number(b.latest?.alertPrice ?? NaN); }
  else if (sortKey === 'targetPrice') { va = Number(a.latest?.targetPrice ?? NaN); vb = Number(b.latest?.targetPrice ?? NaN); }
  else if (sortKey === 'phantomStop') { va = Number(a.latest?.phantomStop ?? NaN); vb = Number(b.latest?.phantomStop ?? NaN); }
  else if (sortKey === 'symbol') { va = a.symbol; vb = b.symbol; }
  else { va = coerce(a[sortKey]); vb = coerce(b[sortKey]); }
  if (Number.isNaN(va) && Number.isNaN(vb)) return 0;
  if (Number.isNaN(va)) return sortDir==='asc'?1:-1;
  if (Number.isNaN(vb)) return sortDir==='asc'?-1:1;
  if (va>vb) return sortDir==='asc'?1:-1;
  if (va<vb) return sortDir==='asc'?-1:1;
  return 0;
}

function compareTrades(a,b){
  let va, vb;
  if (sortKey === 'ts') { va = a.ts || ''; vb = b.ts || ''; }
  else if (sortKey === 'side') { va = a.side || ''; vb = b.side || ''; }
  else if (sortKey === 'state') { va = a.state || ''; vb = b.state || ''; }
  else if (sortKey === 'price') { va = Number(a.price ?? NaN); vb = Number(b.price ?? NaN); }
  else if (sortKey === 'exitPrice') { va = Number(a.exitPrice ?? NaN); vb = Number(b.exitPrice ?? NaN); }
  else if (sortKey === 'exitReason') { va = a.exitReason || ''; vb = b.exitReason || ''; }
  else if (sortKey === 'exitedAt') { va = a.exitedAt || ''; vb = b.exitedAt || ''; }
  else if (sortKey === 'symbol') { va = a.symbol; vb = b.symbol; }
  else { va = coerce(a[sortKey]); vb = coerce(b[sortKey]); }
  if (Number.isNaN(va) && Number.isNaN(vb)) return 0;
  if (Number.isNaN(va)) return sortDir==='asc'?1:-1;
  if (Number.isNaN(vb)) return sortDir==='asc'?-1:1;
  if (va>vb) return sortDir==='asc'?1:-1;
  if (va<vb) return sortDir==='asc'?-1:1;
  return 0;
}

function setHeaderArrows(){
  // clear arrows
  $$('#grid-instruments thead th[role=""button""] .arrow').forEach(el => el.textContent = '');
  $$('#grid-trades thead th[role=""button""] .arrow').forEach(el => el.textContent = '');
  // clear aria-sort on all sortable headers
  $$('#grid-instruments thead th[role=""button""]').forEach(th => th.setAttribute('aria-sort','none'));
  $$('#grid-trades thead th[role=""button""]').forEach(th => th.setAttribute('aria-sort','none'));

  // active grid and header
  const grid = (currentView==='instruments') ? '#grid-instruments' : '#grid-trades';
  const th = document.querySelector(`${grid} thead th[role=""button""][data-key=""${sortKey}""]`);
  if (th){
    const arrow = th.querySelector('.arrow');
    if (arrow) arrow.textContent = (sortDir==='asc' ? '▲' : '▼');
    th.setAttribute('aria-sort', sortDir==='asc' ? 'ascending' : 'descending');
  }
}


// ---------- URL deep-link helpers ----------
function readUrlState(){
  const p = new URLSearchParams(location.search);
  const st = {};
  if (p.has('view')) st.view = (p.get('view') === 'trades' ? 'trades' : 'instruments');
  if (p.has('q')) st.q = p.get('q') || '';
  if (p.has('page')) {
    const n = Number(p.get('page')); if (!Number.isNaN(n) && n > 0) st.page = n;
  }
  if (p.has('pageSize')) {
    const n = Number(p.get('pageSize')); if (!Number.isNaN(n) && n > 0) st.pageSize = n;
  }
  if (p.has('auto')) st.auto = (p.get('auto') === '1' || p.get('auto') === 'true');
    // sort state (optional in URL)
    if (p.has('sortKey')) st.sortKey = p.get('sortKey') || '';
    if (p.has('sortDir')) {
    const d = (p.get('sortDir') || '').toLowerCase();
    if (d === 'asc' || d === 'desc') st.sortDir = d;
    }
  return st;
}
function writeUrlState(){
  const p = new URLSearchParams();
  p.set('view', currentView);
  const q = (elQ.value || '').trim();
  if (q) p.set('q', q);
  p.set('page', String(currentPage));
  p.set('pageSize', String(Number(elPs.value || 25)));
  p.set('sortKey', String(sortKey || ''));
  p.set('sortDir', String(sortDir || 'asc'));
  if (chkAuto.checked) p.set('auto', '1');
  const qs = p.toString();
  const url = qs ? ('?'+qs) : location.pathname;
  history.pushState({ view: currentView, sortKey, sortDir, page: currentPage }, '', url);
}

// debounced writer for rapid UI interactions (e.g., fast header clicks)
const writeUrlStateDebounced = debounce(writeUrlState, 150);


// Browser navigation (Back/Forward) -> re-read URL and repaint
window.addEventListener('popstate', () => {
  const st = readUrlState();          // re-hydrate from URL
  if (st.view) currentView = st.view;
  if (st.page) currentPage = st.page;
  if (st.sortKey) sortKey = st.sortKey;
  if (st.sortDir) sortDir = st.sortDir;
  if (typeof st.q === 'string') elQ.value = st.q;
  if (st.pageSize) elPs.value = String(st.pageSize);
  // arrows + view + data
  setHeaderArrows();                  // re-draw ▲/▼ on the correct grid/column
  showView(currentView);              // refresh grid on the active tab
});


function startTimer(){ stopTimer(); timer = setInterval(()=> refreshCurrent(), REFRESH_MS); startCountdown(REFRESH_MS); }
function stopTimer(){ if (timer) { clearInterval(timer); timer = null; } stopCountdown(); }

function setStatus(text){ elStatus.textContent = text; }
function refreshCurrent(){
  if (currentView==='instruments') loadInstruments(currentPage);
  else loadTrades(currentPage);
  // also refresh health whenever we refresh data
  refreshHealth();
  updateApiLink();
}
function showView(view){
  currentView = view;
  // toggle tabs
  tabInstruments.classList.toggle('active', view==='instruments');
  tabTrades.classList.toggle('active', view==='trades');
  // toggle grids
  gridInstruments.classList.toggle('hidden', view!=='instruments');
  gridTrades.classList.toggle('hidden', view!=='trades');
  // sensible default sort per view (unless prefs override already set)
  if (!prefs.sortKey && !prefs.sortDir) {
    if (view==='instruments') { sortKey = 'symbol'; sortDir = 'asc'; }
    else { sortKey = 'ts'; sortDir = 'desc'; }
  }
  setHeaderArrows();
  refreshCurrent();
  writeUrlState();
  if (chkAuto.checked) { startCountdown(REFRESH_MS); }
  // persist
  prefs.view = currentView; savePrefs(prefs);
updateApiLink();
}

// ---------- Instruments ----------
async function loadInstruments(page){
  const size = Number(elPs.value || 25);
  currentPage = Math.max(1, page || 1);

  const qp = new URLSearchParams();
  qp.set('page', String(currentPage));
  qp.set('pageSize', String(size));
  if (elQ.value.trim()) qp.set('q', elQ.value.trim());
  const url = '/api/instruments/rollup?' + qp.toString();

  setStatus('Loading…');
  let res;
  try { res = await fetch(url, { headers: { 'Accept':'application/json' }}); }
  catch(e) { setStatus('Network error'); gridInstruments.querySelector('tbody').innerHTML = `<tr><td colspan='9'>Network error</td></tr>`; return; }
  if(!res.ok){ setStatus('Error ' + res.status); gridInstruments.querySelector('tbody').innerHTML = `<tr><td colspan='9'>Request failed: ${res.status}</td></tr>`; return; }

  const data = await res.json();
  lastTotal = Number(data.total || 0);
  const pages = totalPages();
  setStatus(`total ${data.total} • page ${data.page}/${pages} • size ${data.pageSize}` + (data.q && data.q!=='(none)' ? ` • q=${data.q}` : ''));
  btnPrev.disabled = currentPage <= 1;
  btnNext.disabled = currentPage >= pages;

  const items = Array.isArray(data.items) ? data.items.slice() : [];
  items.sort(compareInstruments);        // client-side sort within the current page
  lastItemsInstruments = items.slice();  // keep for CSV
  renderInstruments(items);
}

function renderInstruments(items){
  const tbody = gridInstruments.querySelector('tbody');
  if(items.length === 0){ tbody.innerHTML = `<tr><td colspan='9'>No rows.</td></tr>`; return; }
  tbody.innerHTML = '';
  for(const it of items){
    const l = it.latest || {};
    const latestUrl = `/api/instruments/${encodeURIComponent(it.symbol)}/latest`;
    const tr = document.createElement('tr');
    if ((l.state || '').toLowerCase() === 'new') tr.classList.add('newrow');
    tr.innerHTML = `
      <td class='mono'><a href='#' class='sym-link' data-symbol='${it.symbol}'>${it.symbol}</a></td>
      <td class='mono nowrap'>${l.createdAt ?? ''}</td>
      <td>${l.direction ?? ''}</td>
      <td>${l.state ?? ''}</td>
      <td class='mono'>${l.alertPrice ?? ''}</td>
      <td class='mono'>${l.targetPrice ?? ''}</td>
      <td class='mono'>${l.phantomStop ?? ''}</td>
      <td class='flex'>
      <span class='tag' title='New'>${it.counts?.new ?? 0}</span>
      <span class='tag' title='Tracking'>${it.counts?.tracking ?? 0}</span>
      <span class='tag' title='Active'>${it.counts?.active ?? 0}</span>
      <span class='tag' title='Exited'>${it.counts?.exited ?? 0}</span>
      </td>
      <td><a class='mono latest-link' href='${latestUrl}' target='_blank' rel='noreferrer'>Latest JSON</a></td>`;
    tbody.appendChild(tr);
  }
  bindLatestLinks();
  bindSymbolLinks();
}

// ---------- Trades ----------
async function loadTrades(page){
  const size = Number(elPs.value || 25);
  currentPage = Math.max(1, page || 1);

  const qp = new URLSearchParams();
  if (elQ.value.trim()) qp.set('symbol', elQ.value.trim());
  qp.set('page', String(currentPage));
qp.set('pageSize', String(size));
  const url = '/api/trades/summary?' + qp.toString();

  setStatus('Loading…');
  let res;
  try { res = await fetch(url, { headers: { 'Accept':'application/json' }}); }
  catch(e) { setStatus('Network error'); gridTrades.querySelector('tbody').innerHTML = `<tr><td colspan='8'>Network error</td></tr>`; return; }
  if(!res.ok){ setStatus('Error ' + res.status); gridTrades.querySelector('tbody').innerHTML = `<tr><td colspan='8'>Request failed: ${res.status}</td></tr>`; return; }

  const data = await res.json();
  // trades endpoint returns { ok, count, items }
  lastTotal = Number((data.total ?? data.count) || 0);
  const pages = totalPages();
  const apiPage = Number(data.page || currentPage);
const apiSize = Number(data.pageSize || size);
setStatus(`total ${lastTotal} • page ${apiPage}/${pages} • size ${apiSize}` + (elQ.value.trim() ? ` • symbol=${elQ.value.trim()}` : ''));
  btnPrev.disabled = currentPage <= 1;
  btnNext.disabled = currentPage >= pages; 

  const items = Array.isArray(data.items) ? data.items.slice() : [];
  items.sort(compareTrades);
  lastItemsTrades = items.slice();
  renderTrades(items);
}

function renderTrades(items){
  const tbody = gridTrades.querySelector('tbody');
  if(items.length === 0){ tbody.innerHTML = `<tr><td colspan='8'>No rows.</td></tr>`; return; }
  tbody.innerHTML = '';
  for(const it of items){
    const tr = document.createElement('tr');
    tr.innerHTML = `
      <td class='mono'>${it.symbol ?? ''}</td>
      <td class='mono nowrap'>${it.ts ?? ''}</td>
      <td>${it.side ?? ''}</td>
      <td>${it.state ?? ''}</td>
      <td class='mono'>${it.price ?? ''}</td>
      <td class='mono'>${it.exitPrice ?? ''}</td>
      <td>${it.exitReason ?? ''}</td>
      <td class='mono nowrap'>${it.exitedAt ?? ''}</td>`;
    tbody.appendChild(tr);
  }
}

function updateApiLink(){
  const a = $('#lnkApi');
  if (!a) return;

  if (currentView !== 'trades') {
    a.style.display = 'none';
    a.removeAttribute('href');
    return;
  }

  const size = Number(elPs.value || 25);
  const qp = new URLSearchParams();
  qp.set('page', String(currentPage));
  qp.set('pageSize', String(size));
  const q = (elQ.value || '').trim();
  if (q) qp.set('symbol', q);

  a.href = '/api/trades/summary?' + qp.toString();
  a.style.display = '';
}

// ---------- CSV (per view) ----------
function csvEscape(s){
  const str = (s ?? '').toString();
  if (/[\x22,\n]/.test(str)) { const q = String.fromCharCode(34); return q + str.replace(/\x22/g, q + q) + q; }
  return str;
}
function downloadCsv(){

if (currentView==='instruments'){
  const rows = [];

// include current view state as CSV metadata rows
const sk = String(sortKey || 'symbol');
const sd = String(sortDir || 'asc');
const ps = Number(elPs.value || 25);
const qv = (elQ.value || '').trim();

// two metadata rows + a blank line
rows.push(['View','Sort Key','Sort Dir','Page','Page Size','Filter'].join(','));
rows.push([currentView, sk, sd, String(currentPage), String(ps), qv].map(csvEscape).join(','));
rows.push(''); // spacer before the table header

    rows.push(['Symbol','Latest','Dir','State','Alert','Target','P-Stop','New','Tracking','Active','Exited'].join(','));
    for (const it of lastItemsInstruments){
      const l = it.latest || {};
      rows.push([
        it.symbol,
        l.createdAt ?? '',
        l.direction ?? '',
        l.state ?? '',
        l.alertPrice ?? '',
        l.targetPrice ?? '',
        l.phantomStop ?? '',
        it.counts?.new ?? 0,
        it.counts?.tracking ?? 0,
        it.counts?.active ?? 0,
        it.counts?.exited ?? 0
      ].map(csvEscape).join(','));
    }
    const blob = new Blob([rows.join('\n')], {type:'text/csv;charset=utf-8;'});
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    const qSafe = qv.replace(/[^a-z0-9-_]+/gi,'_').slice(0,40) || 'all';
    a.download = `emperizer_instruments_${sk}-${sd}_p${currentPage}_ps${ps}_q${qSafe}.csv`;

    document.body.appendChild(a); a.click(); URL.revokeObjectURL(a.href); a.remove();
  } else {
    if (!lastItemsTrades.length) return;
    const rows = [];

    // include current view state as CSV metadata rows (trades defaults)
    const sk = String(sortKey || 'ts');
    const sd = String(sortDir || 'desc');
    const ps = Number(elPs.value || 25);
    const qv = (elQ.value || '').trim();

    // two metadata rows + a blank line
    rows.push(['View','Sort Key','Sort Dir','Page','Page Size','Filter'].join(','));
    rows.push([currentView, sk, sd, String(currentPage), String(ps), qv].map(csvEscape).join(','));
    rows.push('');

    rows.push(['Symbol','Time','Side','State','Price','Exit Price','Exit Reason','Exited At'].join(','));
    for (const it of lastItemsTrades){
      rows.push([
        it.symbol ?? '',
        it.ts ?? '',
        it.side ?? '',
        it.state ?? '',
        it.price ?? '',
        it.exitPrice ?? '',
        it.exitReason ?? '',
        it.exitedAt ?? ''
      ].map(csvEscape).join(','));
    }
    const blob = new Blob([rows.join('\n')], {type:'text/csv;charset=utf-8;'});
    const a = document.createElement('a');
    a.href = URL.createObjectURL(blob);
    const qSafe = qv.replace(/[^a-z0-9-_]+/gi,'_').slice(0,40) || 'all';
    a.download = `emperizer_trades_${sk}-${sd}_p${currentPage}_ps${ps}_q${qSafe}.csv`;

    document.body.appendChild(a); a.click(); URL.revokeObjectURL(a.href); a.remove();
  }
}

// ---------- Modal helpers ----------
let currentModalUrl = '';
function showModal(json, url){
  currentModalUrl = url || '';
  modalPre.textContent = JSON.stringify(json, null, 2);
  modalBg.style.display = 'block';
  modal.style.display = 'block';
}
function hideModal(){
  modal.style.display = 'none';
  modalBg.style.display = 'none';
  currentModalUrl = '';
}
function bindLatestLinks(){
  // Intercept normal click on Latest JSON; allow ctrl/cmd/middle clicks to open new tab
  $$('.latest-link').forEach(a => {
    a.addEventListener('click', async (e) => {
      if (e.ctrlKey || e.metaKey || e.button === 1) return; // allow open in new tab
      e.preventDefault();
      const url = a.getAttribute('href');
      try{
        const res = await fetch(url, { headers: { 'Accept':'application/json' }});
        if(!res.ok){ showModal({ ok:false, status: res.status }, url); return; }
        const data = await res.json();
        showModal(data, url);
      }catch(err){
        showModal({ ok:false, error: 'Network error' }, url);
      }
    });
  });
}
function bindSymbolLinks(){
  $$('.sym-link').forEach(a => {
    a.addEventListener('click', (e) => {
      e.preventDefault();
      const sym = a.getAttribute('data-symbol') || '';
      // fill filter, switch to Trades, refresh
      elQ.value = sym;
      prefs.q = sym; savePrefs(prefs);
      showView('trades');       // switches tab and triggers refreshCurrent()
      // restart countdown if auto is on
      if (chkAuto.checked) startCountdown(REFRESH_MS);
    });
  });
}

btnClose.addEventListener('click', hideModal);
modalBg.addEventListener('click', hideModal);
document.addEventListener('keydown', (e)=>{ if(e.key==='Escape') hideModal(); });
btnCopy.addEventListener('click', async ()=>{
  try { await navigator.clipboard.writeText(modalPre.textContent || ''); btnCopy.textContent = 'Copied!'; setTimeout(()=> btnCopy.textContent = 'Copy', 800); }
  catch { btnCopy.textContent = 'Failed'; setTimeout(()=> btnCopy.textContent = 'Copy', 800); }
});
btnOpen.addEventListener('click', ()=>{ if(currentModalUrl) window.open(currentModalUrl, '_blank', 'noreferrer'); });

// ---------- Events ----------
btnRefresh.addEventListener('click', ()=> { refreshCurrent(); if (chkAuto.checked) startCountdown(REFRESH_MS); });
btnPrev.addEventListener('click', ()=>{ if(currentPage>1) { currentPage -= 1; writeUrlState(); refreshCurrent(); if (chkAuto.checked) startCountdown(REFRESH_MS); } });
btnNext.addEventListener('click', ()=>{ if(currentPage<totalPages()) { currentPage += 1; writeUrlState(); refreshCurrent(); if (chkAuto.checked) startCountdown(REFRESH_MS); } });

// keyboard shortcuts: Alt+, (prev), Alt+. (next), Alt+C (copy link)
document.addEventListener('keydown', (e)=>{
  if (e.altKey && !e.ctrlKey && !e.shiftKey && !e.metaKey) {
    // Alt+, = Prev
    if (e.key === ',' && currentPage > 1) {
      e.preventDefault();
      btnPrev.click();
      return;
    }
    // Alt+. = Next
    if (e.key === '.' && currentPage < totalPages()) {
      e.preventDefault();
      btnNext.click();
      return;
    }
    // Alt+C = Copy link
    if (e.key.toLowerCase() === 'c') {
      e.preventDefault();
      btnCopyLink.click();
      return;
    }
  }
});

elQ.addEventListener('keydown', (e)=>{ if(e.key==='Enter') { currentPage = 1; writeUrlState(); refreshCurrent(); if (chkAuto.checked) startCountdown(REFRESH_MS); prefs.q = elQ.value; savePrefs(prefs); } });
elPs.addEventListener('change', FX2Util.debounce(()=>{ currentPage = 1; writeUrlState(); refreshCurrent(); if (chkAuto.checked) startCountdown(REFRESH_MS); prefs.pageSize = Number(elPs.value || 25); savePrefs(prefs); }, 400));
btnCsv.addEventListener('click', function () {
  const view = currentView; // 'instruments' | 'trades'
  const rows = [];

  if (view === 'instruments') {
    rows.push(['Symbol','Latest','Dir','State','Alert','Target','P-Stop','Counts(N,T,A,X)']);
    (lastItemsInstruments || []).forEach(function (it) {
      const l = it.latest || {};
      const counts = it.counts || {};
      rows.push([
        it.symbol || '',
        l.createdAt || '',
        l.direction || '',
        l.state || '',
        (l.alertPrice != null ? String(l.alertPrice) : ''),
        (l.targetPrice != null ? String(l.targetPrice) : ''),
        (l.phantomStop != null ? String(l.phantomStop) : ''),
        [counts.new||0, counts.tracking||0, counts.active||0, counts.exited||0].join('/')
      ]);
    });
  } else {
    rows.push(['Symbol','Time','Side','State','Price','Exit Price','Exit Reason','Exited At']);
    (lastItemsTrades || []).forEach(function (t) {
      rows.push([
        t.symbol || '',
        t.ts || '',
        t.side || '',
        t.state || '',
        (t.price != null ? String(t.price) : ''),
        (t.exitPrice != null ? String(t.exitPrice) : ''),
        t.exitReason || '',
        t.exitedAt || ''
      ]);
    });
  }

  const qv = (elQ.value || '').trim();
  const ps = Number(elPs.value || 25);
  const file = `emperizer_${view}_p${String(currentPage)}_${String(ps)}${qv ? '_' + qv : ''}.csv`;
  window.FX2Util.downloadCsv(file, rows);
});

// Copy current deep-link to clipboard (toolbar button)
btnCopyLink?.addEventListener('click', async () => {
  // ensure URL reflects current state at the moment of click
  writeUrlState();
  const ok = await window.FX2Util.copyText(location.href);
  const old = btnCopyLink.textContent;
  btnCopyLink.textContent = ok ? 'Copied!' : 'Copy failed';
  setTimeout(() => { btnCopyLink.textContent = old; }, 1000);
  showToast(ok ? 'Copied link to clipboard' : 'Copy failed');
});

chkAuto.addEventListener('change', ()=>{ if (chkAuto.checked) startTimer(); else stopTimer(); prefs.auto = chkAuto.checked; savePrefs(prefs); });
document.addEventListener('visibilitychange', ()=>{ if (document.hidden) { stopTimer(); } else if (chkAuto.checked) { startTimer(); } });

// header click sorting (both grids)
function bindHeaderClicks(){
  $$('#grid-instruments thead th[role=""button""]').forEach(th => {
    th.addEventListener('click', () => {
      const key = th.getAttribute('data-key') || 'symbol';
      if (sortKey === key) { sortDir = (sortDir === 'asc') ? 'desc' : 'asc'; }
      else { sortKey = key; sortDir = (key === 'counts' || key === 'createdAt') ? 'desc' : 'asc'; }
      prefs.sortKey = sortKey; prefs.sortDir = sortDir; savePrefs(prefs);
      setHeaderArrows();
      writeUrlStateDebounced();
      loadInstruments(currentPage);

      if (chkAuto.checked) startCountdown(REFRESH_MS);
    });
  });
  $$('#grid-trades thead th[role=""button""]').forEach(th => {
    th.addEventListener('click', () => {
      const key = th.getAttribute('data-key') || 'ts';
      if (sortKey === key) { sortDir = (sortDir === 'asc') ? 'desc' : 'asc'; }
      else { sortKey = key; sortDir = (key === 'ts') ? 'desc' : 'asc'; }
      prefs.sortKey = sortKey; prefs.sortDir = sortDir; savePrefs(prefs);
      setHeaderArrows();
      writeUrlStateDebounced();
      loadTrades(currentPage);
      if (chkAuto.checked) startCountdown(REFRESH_MS);
    });
  });
}

// tab switching
tabInstruments.addEventListener('click', ()=> showView('instruments'));
tabTrades.addEventListener('click', ()=> showView('trades'));

// ---------- Restore from URL, then prefs ----------
const urlState = readUrlState();

if (urlState.pageSize) { elPs.value = String(urlState.pageSize); }
else if (prefs.pageSize) { elPs.value = String(prefs.pageSize); }

if (typeof urlState.auto === 'boolean') { chkAuto.checked = urlState.auto; }
else if (typeof prefs.auto === 'boolean') { chkAuto.checked = !!prefs.auto; }

if (typeof urlState.q === 'string') { elQ.value = urlState.q; }
else if (prefs.q) { elQ.value = prefs.q; }

if (urlState.view) {
  currentView = urlState.view;           // URL wins
} else if (prefs.view) {
  currentView = (prefs.view === 'trades' ? 'trades' : 'instruments');
} else {
  currentView = 'instruments';           // cold start default
}

// currentPage defaults to 1 unless URL says otherwise
if (urlState.page) { currentPage = urlState.page; }

if (urlState.sortKey) { sortKey = urlState.sortKey; }
else if (prefs.sortKey) { sortKey = prefs.sortKey; }

if (urlState.sortDir) { sortDir = urlState.sortDir; }
else if (prefs.sortDir) { sortDir = prefs.sortDir; }

// init
bindHeaderClicks();
setHeaderArrows();
showView(currentView); // use restored preference
if (chkAuto.checked) startTimer();
refreshHealth(); // paint footer once at start

})();
</script>

<!-- Keyboard shortcuts hint -->
<div id='kb-hint' style='
  position: fixed; left: 12px; bottom: 10px;
  font: 12px/1.2 -apple-system,BlinkMacSystemFont,Segoe UI,Roboto,Helvetica,Arial,sans-serif;
  color: #666; background: rgba(255,255,255,.88); border: 1px solid #ddd;
  padding: 6px 8px; border-radius: 6px; box-shadow: 0 1px 3px rgba(0,0,0,.06);
  z-index: 9999; user-select: none;'>
  Shortcuts: <b>Alt + ,</b>&nbsp;&nbsp;<b>Alt + .</b>&nbsp;&nbsp;<b>Alt + C</b>
</div>

</body>
</html>";

    // --- Server-side aria-sort injection for initial HTML (PowerShell test needs this) ---
    {
        // Read requested state (with sensible defaults matching the UI)
        var q = HttpContext?.Request?.Query;
        var viewParam = q?["view"].ToString();
        var view = string.Equals(viewParam, "trades", StringComparison.OrdinalIgnoreCase) ? "trades" : "instruments";
        var sortKey = q?["sortKey"].ToString();
        var sortDir = q?["sortDir"].ToString()?.ToLowerInvariant();

                if (string.IsNullOrWhiteSpace(sortKey))
            sortKey = (view == "trades") ? "ts" : "symbol";
        if (sortDir != "asc" && sortDir != "desc")
            sortDir = (view == "trades") ? "desc" : "asc";

        var expected = (sortDir == "asc") ? "ascending" : "descending";
        var tableId = (view == "trades") ? "grid-trades" : "grid-instruments";

        // Isolate the THEAD for the active grid only, then set aria-sort for the active column
        var rxThead = new Regex("(<table\\s+id='" + tableId + "'[^>]*>\\s*<thead>)([\\s\\S]*?)(</thead>)",
                                RegexOptions.IgnoreCase);
        var m = rxThead.Match(html);
        if (m.Success)
        {
            var thead = m.Groups[2].Value;

            // Replace only the active column's aria-sort="..."; others remain 'none'
            var rxActiveTh = new Regex("(<th\\b[^>]*data-key='" + Regex.Escape(sortKey) + "'[^>]*aria-sort=')[^']*(')",
                                        RegexOptions.IgnoreCase);
            var newThead = rxActiveTh.Replace(thead, "$1" + expected + "$2", 1);

            // Splice back into the full HTML
            html = html.Substring(0, m.Groups[2].Index) + newThead + html.Substring(m.Groups[2].Index + m.Groups[2].Length);
        }
    }
    // --- end server-side aria-sort injection ---


            return new ContentResult
            {
                Content = html,
                ContentType = "text/html; charset=utf-8",
                StatusCode = 200
            };
        }
    }
}


