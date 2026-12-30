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
    section {width:224px;font:12px/1.3 "Segoe UI",sans-serif;color:#f6f7ff}
    header,aside {border:1px solid #3b4357;border-radius:8px;background:#14171f;box-shadow:0 2px 6px #08091838}
    header {display:flex;height:24px;align-items:center;overflow:hidden;background:linear-gradient(#1d222e,#14171f)}
    button {display:flex;align-items:center;justify-content:center;gap:7px;cursor:pointer;background:none;border:0;
      color:#a6acbe;font:600 12px "Segoe UI",sans-serif;height:24px;padding:0 6px}
    button:hover {background:#28344d;color:white}
    button:focus-visible {outline:2px solid #89afff;outline-offset:-2px}
    .primary {flex:1;min-width:0;gap:6px;justify-content:flex-start;padding:0 6px;color:#f2f3fa;white-space:nowrap}
    .primary:hover {background:#212d46}
    .primary svg {width:17px;height:17px}
    .primary b {margin-left:auto;font:700 10px "Segoe UI",sans-serif;letter-spacing:.2px;
      border-radius:4px;padding:1px 4px;background:#243656;color:#abcbff}
    .primary.stream b {background:#292f3e;color:#c4ccdd}
    header button+button {width:27px;flex:none;box-shadow:inset 1px 0 #ffffff12}
    header button:last-child:hover {background:#923947}
    svg {width:14px;height:14px;flex:none}
    aside {position:absolute;width:214px;padding:4px;overflow:auto;overscroll-behavior:contain}
    aside button {border-radius:5px}
    p {margin:4px;color:#f2f3fa} aside button {width:100%;justify-content:space-between;padding:0 6px}
    aside button:last-child {font-weight:400;color:#a6acbe}
    small {font-weight:400;color:#a6acbe;max-width:142px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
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
  const main = make('button',bar);
  main.className='primary';
  const ns='http://www.w3.org/2000/svg';
  const mark=document.createElementNS(ns,'svg');
  mark.setAttribute('viewBox','37 36 182 184');
  mark.setAttribute('aria-hidden','true');
  for (const [fill,d] of [
    ['#628fff','M70 47L128 105 186 47 186 70 128 128 70 70Z M74 128L90 144 90 177 74 189Z M182 128L166 144 166 177 182 189Z'],
    ['#f6f5f1','M47 63L128 143 209 63 209 209 193 197 193 102 128 166 63 102 63 197 47 209Z']
  ]) {
    const part=document.createElementNS(ns,'path');
    part.setAttribute('d',d);
    part.setAttribute('fill',fill);
    mark.append(part);
  }
  main.append(mark);
  const caption=make('span',main);
  const badge=make('b',main);
  const nativeDownload=()=>youtube ? document.querySelector('ytd-watch-metadata ytd-download-button-renderer button:not(:disabled), ytd-watch-metadata button[aria-label="Download"]:not(:disabled)') : null;
  function action(video) {
    const file=files(video)[0];
    if (file) return ['Download video',file.format,true];
    if (nativeDownload()?.getClientRects().length) return ['Show download','SITE',false];
    if (document.pictureInPictureEnabled && !video.disablePictureInPicture && video.videoWidth)
      return [document.pictureInPictureElement===video ? 'Exit mini player' : 'Mini player','STREAM',false];
    return ['Video options','STREAM',false];
  }
  const menu = icon('Choose video format','M6 9l6 6 6-6');
  const hide=icon('Hide for this video','M6 6l12 12M18 6 6 18');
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
        if ((!v.readyState && !files(v).length) || dismissed.get(v) === key(v)) continue;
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
    const [title,format,direct]=action(best);
    if (caption.textContent!==title || badge.textContent!==format) {
      expand(false);
      caption.textContent=title;
      badge.textContent=format;
      main.classList.toggle('stream',!direct);
      main.title=direct ? 'Download video with Meridian' : title + ' - No direct file';
      main.setAttribute('aria-label',title);
      menu.title=direct ? 'Choose video format' : 'Meridian options';
      menu.setAttribute('aria-label',menu.title);
    }
    place(rect,players);
  }
  // Try the lower edge first, then either side and finally the exterior upper edge.
  function place(rect,players) {
    const gap=6, w=224, h=26;
    const width=document.documentElement.clientWidth, height=innerHeight;
    const x=Math.max(gap,Math.min(Math.floor(rect.right)-w,width-w-gap));
    const y=Math.max(gap,Math.min(Math.floor(rect.bottom)-h,height-h-gap));
    const clear=(l,t,bh)=>l>=gap && l+w<=width-gap && t>=gap && t+bh<=height-gap &&
      players.every(r=>l+w<=r.left || l>=r.right || t+bh<=r.top || t>=r.bottom);
    const spots=[[x,Math.ceil(rect.bottom)+gap],[Math.ceil(rect.right)+gap,y],
      [Math.floor(rect.left)-gap-w,y],[x,Math.floor(rect.top)-gap-h]];
    const spot=spots.find(([l,t])=>clear(l,t,h));
    if (!spot) {host.remove();expand(false);return;}
    const [left,top]=spot;
    host.style.setProperty('left',left+'px','important');
    host.style.setProperty('top',top+'px','important');
    if (!host.isConnected) document.documentElement.append(host);
    if (panel.hidden) return;
    // The menu can open beside the bar when vertical space is tight.
    const slots=[[left,top+h+gap,1],[left,top-gap,-1],[left-gap-w,top,1],[left+w+gap,top,1],
      [left-gap-w,top+h,-1],[left+w+gap,top+h,-1]];
    for (let size=130;size>=34;size-=24) {
      for (const [l,t,dir] of slots) {
        const start=dir===1 ? t : t-size;
        if (!clear(l,start,size)) continue;
        panel.style.visibility='visible';
        panel.style.left=l-left+'px';
        panel.style.top=dir===1 ? t-top+'px' : 'auto';
        panel.style.bottom=dir===1 ? 'auto' : top+h-t+'px';
        panel.style.maxHeight=size-10+'px';
        return;
      }
    }
    expand(false);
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
    panel.style.visibility='hidden';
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
    if (!choices.length) make('p',panel,'Stream only - No direct file');
    make('button',panel,'Hide for this video').onclick=dismiss;
  }
  function dismiss() {
    if (!current) return;
    dismissed.set(current,key(current));
    refresh();
  }
  hide.onclick=dismiss;
  main.onclick=async e=>{
    if (!current || !e.isTrusted || signature!==key(current)) return;
    const first=files(current)[0];
    if (first) return download(e,first.url);
    const native=nativeDownload();
    if (native?.getClientRects().length) {
      native.scrollIntoView({block:'center'});
      native.focus({preventScroll:true});
      return;
    }
    if (caption.textContent==='Video options') return options();
    try {
      if (document.pictureInPictureElement===current) await document.exitPictureInPicture();
      else await current.requestPictureInPicture();
      schedule();
    } catch { status('Mini player unavailable'); }
  };
  menu.onclick=options;

  root.addEventListener('keydown',e=>{ if(e.key==='Escape'){expand(false);main.focus();} });
  document.addEventListener('pointerdown',e=>{if(e.target!==host && !panel.hidden) expand(false);},true);
  for(const name of ['play','pause','enterpictureinpicture','leavepictureinpicture','loadedmetadata','emptied','fullscreenchange','visibilitychange','scroll','resize'])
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
