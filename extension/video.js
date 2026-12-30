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
    section {display:flex;flex-direction:row-reverse;align-items:start;gap:5px;width:max-content;
      font:12px/1.3 "Segoe UI",sans-serif;color:#f6f7ff}
    header,aside {background:#191b29;border:1px solid #46495e;border-radius:9px;padding:2px}
    header {display:flex;align-items:center}
    button {display:flex;align-items:center;justify-content:center;gap:8px;cursor:pointer;background:none;border:0;
      color:#c6c9dd;font:600 12px "Segoe UI",sans-serif;border-radius:6px;height:24px;padding:0 3px}
    button:hover {background:#ffffff18;color:white} button:focus-visible {outline:2px solid #bbb7ff;outline-offset:-2px}
    button.primary {background:linear-gradient(125deg,#6759ee,#4c40ce);color:white;width:26px}
    button.primary:hover {filter:brightness(1.14)}
    svg {width:14px;height:14px}
    aside {width:166px;max-height:144px;overflow:auto;overscroll-behavior:contain}
    p {margin:4px;color:#e2e4f7} aside button {width:100%;justify-content:space-between;padding:0 6px}
    aside button:last-child {font-weight:400;color:#bbbfd4}
    small {font-weight:400;color:#bcbfd8;max-width:104px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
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
  main.title = 'Download video with Meridian';
  const menu = icon('Choose video format','M6 9l6 6 6-6');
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
    if (!globalThis.chrome?.runtime?.id) { host.remove(); watch(null); clearInterval(idle); return; }
    const players = [];
    let best, rect, score = 0;
    if (settings?.videoOverlay && !document.fullscreenElement && !document.hidden && !blocked(location.hostname)) {
      for (const v of document.getElementsByTagName('video')) {
        if (!v.checkVisibility({opacityProperty:true,visibilityProperty:true})) continue;
        const player = youtube && v.closest('#movie_player');
        const r = (player || v).getBoundingClientRect();
        players.push(r);
        if (v.readyState < 1 || dismissed.get(v) === key(v)) continue;
        const w = Math.min(innerWidth,r.right)-Math.max(0,r.left);
        const h = Math.min(innerHeight,r.bottom)-Math.max(0,r.top);
        const rank = w*h*(v.paused ? 1 : 4);
        if (w >= 250 && h >= 130 && rank > score) { best=v; rect=r; score=rank; }
      }
    }
    // Never offer an empty menu for a stream, including YouTube blob players.
    if (!best || !files(best).length) {
      if (!document.getElementsByTagName('video').length || !settings?.videoOverlay || document.hidden) {
        clearInterval(idle);
        idle=undefined;
      }
      watch(null);
      current=null;
      host.remove();
      expand(false);
      return;
    }
    idle ??= setInterval(schedule,1000);
    watch((youtube && best.closest('#movie_player')) || best);
    const next = key(best);
    if (best !== current || next !== signature) {
      current=best; signature=next; expand(false); clearTimeout(feedback);
    }
    const gap = 6;
    const width = document.documentElement.clientWidth;
    const right = Math.min(width-gap, Math.floor(rect.right));
    const top = Math.ceil(rect.bottom)+gap;
    // Reserve enough width for the expanded menu and avoid stacked players.
    let room = document.documentElement.clientHeight-top-gap;
    for (const r of players) {
      if (r.left < right && r.right > right-229 && r.bottom > top)
        room = Math.min(room,Math.floor(r.top)-top-gap);
    }
    if (room < 30 || right < 235) {
      host.remove();
      expand(false);
      return;
    }
    // Keep the panel alongside the button, entirely below the player.
    panel.style.maxHeight = Math.min(room-6,144)+'px';
    host.style.setProperty('right',innerWidth-right+'px','important');
    host.style.setProperty('top',top+'px','important');
    if (!host.isConnected) document.documentElement.append(host);
  }
  function schedule() { if (!frame) frame=requestAnimationFrame(refresh); }
  const resize = new ResizeObserver(schedule);
  let observed;
  function watch(player) {
    if (player === observed) return;
    resize.disconnect();
    observed = player;
    if (player) resize.observe(player);
  }
  function heading() {
    clearTimeout(feedback);
    panel.replaceChildren();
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
    make('button',panel,'Hide for this video').onclick=()=>{
      dismissed.set(current,key(current));
      refresh();
    };
  }
  main.onclick=e=>{
    const first=current && files(current)[0];
    if (first) download(e,first.url);
  };
  menu.onclick=options;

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

})();
