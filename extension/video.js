(() => {
  const formats = /\.(mp4|webm|mkv)$/i;
  const youtube = /(^|\.)youtube\.com$/.test(location.hostname);
  const dismissed = new WeakMap();
  let settings, current, signature, frame, idle, feedback, sending = false;
  const host = document.createElement('div');
  const root = host.attachShadow({mode: 'closed'});
  const make = (tag, parent, text) => {
    const el = document.createElement(tag);
    if (text) el.textContent = text;
    parent.append(el);
    return el;
  };
  make('style', root, `
    :host {all:initial;position:fixed!important;z-index:2147483647!important;direction:ltr!important}
    section {font:13px/1.45 "Segoe UI",sans-serif;color:#f6f7ff;width:max-content;max-width:calc(100vw - 28px)}
    header,aside {background:#131520f5;border:1px solid #ffffff36;border-radius:14px;padding:4px;box-shadow:0 5px 24px #0005}
    header {display:flex;gap:2px;align-items:center;margin-left:auto;width:max-content}
    button {display:flex;align-items:center;justify-content:center;gap:8px;cursor:pointer;background:none;border:0;
      color:#d9dbf1;font:600 13px "Segoe UI",sans-serif;border-radius:10px;height:33px;padding:0 8px}
    button:hover {background:#ffffff18;color:white} button:focus-visible {outline:2px solid #bbb7ff}
    button:first-child.primary {background:linear-gradient(125deg,#6759ee,#4c40ce);color:white;padding:0 13px}
    button.primary:hover {filter:brightness(1.14)}
    svg {width:16px;height:16px} aside {width:230px;max-width:calc(100vw - 52px);margin-top:6px;padding:10px}
    strong {display:block;color:#b8b7ff;font-size:11px;letter-spacing:1.4px;margin:3px 6px 7px}
    p {margin:5px 6px;color:#e2e4f7} aside button {width:100%;justify-content:space-between}
    small {font-weight:400;color:#bcbfd8;max-width:150px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
  `);
  const box = make('section', root);
  box.setAttribute('aria-label', 'Meridian video downloads');
  const bar = make('header', box);
  function icon(label, path) {
    const button = make('button', bar);
    button.title = label;
    button.setAttribute('aria-label', label);
    const ns = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(ns,'svg');
    svg.setAttribute('viewBox','0 0 24 24');
    const line = document.createElementNS(ns,'path');
    for (const [k,v] of Object.entries({d:path,stroke:'currentColor','stroke-width':2,fill:'none','stroke-linecap':'round','stroke-linejoin':'round'})) line.setAttribute(k,v);
    svg.append(line);
    button.append(svg);
    return button;
  }
  const main = icon('Download video','M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5');
  main.className = 'primary';
  const label = make('span', main);
  const menu = icon('Choose video format','M6 9l6 6 6-6');
  const close = icon('Hide for this video','M6 6l12 12M18 6 6 18');
  const panel = make('aside', box);
  panel.setAttribute('aria-live','polite');
  function expand(open) {
    panel.hidden = !open;
    menu.setAttribute('aria-expanded', String(open));
    if (!open) panel.replaceChildren();
  }
  expand(false);
  const blocked = name => settings.exclusions.some(x => name === x || name.endsWith('.' + x));
  function files(video) {
    const results = new Map();
    if (video.mediaKeys || video.srcObject || video.controlsList.contains('nodownload')) return [];
    for (const src of [video.currentSrc,video.src,...Array.from(video.querySelectorAll('source[src]'), n => n.src)]) {
      if (!src || src.length > 8192) continue;
      try {
        const u = new URL(src);
        const match = formats.exec(u.pathname);
        if (match && /^https?:$/.test(u.protocol) && !u.username && !u.password && !blocked(u.hostname))
          results.set(u.href, {url:u.href,format:match[1].toUpperCase(),name:u.pathname.split('/').pop()});
      } catch { /* Non-URL media source */ }
    }
    return [...results.values()];
  }
  function key(v) { return location.href + '|' + (v.currentSrc || v.src); }
  function refresh() {
    frame = 0;
    if (!globalThis.chrome?.runtime?.id) { host.remove(); clearInterval(idle); return; }
    let best, rect, score = 0;
    if (settings?.videoOverlay && !document.hidden && !blocked(location.hostname)) {
      for (const v of document.getElementsByTagName('video')) {
        if (v.readyState < 1 || dismissed.get(v) === key(v) || !v.checkVisibility({opacityProperty:true,visibilityProperty:true})) continue;
        const player = youtube && v.closest('#movie_player');
        const r = (player || v).getBoundingClientRect();
        const w = Math.min(innerWidth,r.right)-Math.max(0,r.left);
        const h = Math.min(innerHeight,r.bottom)-Math.max(0,r.top);
        const rank = w*h*(v.paused ? 1 : 4);
        if (w >= 250 && h >= 130 && rank > score) { best=v; rect=r; score=rank; }
      }
    }
    if (!best) {
      if (!document.getElementsByTagName('video').length || !settings?.videoOverlay || document.hidden) {
        clearInterval(idle);
        idle=undefined;
      }
      current=null;
      host.remove();
      expand(false);
      return;
    }
    idle ??= setInterval(schedule,1000);
    const next = key(best);
    if (best !== current || next !== signature) {
      current=best; signature=next; expand(false); clearTimeout(feedback);
    }
    const direct = files(best).length > 0;
    menu.style.display = direct ? '' : 'none';
    const title = direct ? 'Download video' : youtube ? 'YouTube options' : 'Video options';
    if (label.textContent !== title) {
      expand(false);
      label.textContent=title;
      main.title=title;
      main.setAttribute('aria-label',title);
    }
    const parent = document.fullscreenElement || document.documentElement;
    if (!parent || parent instanceof HTMLVideoElement) { host.remove(); return; }
    if (host.parentNode !== parent) parent.append(host);
    host.style.setProperty('right',Math.max(0,innerWidth-rect.right)+12+'px','important');
    host.style.setProperty('top',Math.min(Math.max(0,rect.top)+12,Math.max(0,innerHeight-box.offsetHeight-10))+'px','important');
  }
  function schedule() { if (!frame) frame=requestAnimationFrame(refresh); }
  function heading() {
    clearTimeout(feedback);
    panel.replaceChildren();
    make('strong', panel, 'MERIDIAN');
    expand(true);
    schedule();
  }
  function status(text) {
    heading();
    make('p', panel, text);
    feedback=setTimeout(()=>expand(false),4500);
  }
  async function download(event,url) {
    if (!event.isTrusted || sending || !current || signature !== key(current) || !files(current).some(f=>f.url===url)) return;
    sending=true;
    const saved=signature;
    status('Contacting Meridian…');
    let result;
    try { result=await chrome.runtime.sendMessage({type:'video',url}); }
    catch { /* Extension reloaded */ }
    finally { sending=false; }
    if (signature===saved) status(result?.accepted ? 'Confirm the download in Meridian.' : 'Could not open Meridian. Check the Windows connection.');
  }
  function options() {
    if (!panel.hidden) return expand(false);
    heading();
    const choices=files(current);
    for (const item of choices) {
      const b=make('button',panel,item.format);
      make('small',b,item.name);
      b.onclick=e=>download(e,item.url);
    }
    if (!choices.length) {
      make('p',panel,youtube ? 'No direct video file. Use Download below the YouTube player or in its More menu, if available.' : 'No direct video file. Use the player’s own download option if available.');
      if (youtube) {
        const native=document.querySelector('ytd-watch-metadata ytd-download-button-renderer button, ytd-watch-metadata button[aria-label="Download"]');
        if (native?.getClientRects().length) make('button',panel,'Show YouTube Download ↓').onclick=()=>{
          native.scrollIntoView({block:'center',behavior:'smooth'});
          native.focus({preventScroll:true});
          expand(false);
        };
      }
    }
  }
  main.onclick=e=>{
    const first=files(current)[0];
    if (first) download(e,first.url); else options();
  };
  menu.onclick=options;
  close.onclick=()=>{ dismissed.set(current,key(current)); refresh(); };
  root.addEventListener('keydown',e=>{ if(e.key==='Escape'){expand(false);main.focus();} });
  document.addEventListener('pointerdown',e=>{if(e.target!==host && !panel.hidden) expand(false);},true);
  for(const name of ['play','pause','loadedmetadata','emptied','fullscreenchange','visibilitychange','scroll','resize'])
    window.addEventListener(name,schedule,{capture:true,passive:true});
  const defaults={videoOverlay:true,exclusions:[]};
  chrome.storage.onChanged.addListener((changes,area)=>{
    if(area==='local' && settings) {
      for(const k of Object.keys(defaults)) if(changes[k]) settings[k]=changes[k].newValue ?? defaults[k];
      expand(false);schedule();
    }
  });
  chrome.storage.local.get(defaults).then(s=>{settings=s;schedule();});
  document.addEventListener('loadedmetadata',schedule,true);
})();
