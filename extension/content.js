(() => {
  let settings = { enabled: false, exclusions: [] };
  const types = /\.(zip|7z|rar|gz|tar|iso|exe|msi|pdf|mp4|mkv|webm|mp3|flac|wav)$/i;
  const excluded = h => settings.exclusions.some(x => h === x || h.endsWith('.' + x));
  chrome.storage.local.get(settings).then(s => settings = s);
  chrome.storage.onChanged.addListener((changes, area) => { if (area === 'local') for (const k of ['enabled', 'exclusions']) if (changes[k]) settings[k] = changes[k].newValue; });
  chrome.runtime.onMessage.addListener((msg, sender, reply) => {
    if (msg?.type !== 'list' || sender.id !== chrome.runtime.id || excluded(location.hostname)) return;
    const urls = new Set();
    for (const node of document.querySelectorAll('a[href],video,audio,video source,audio source')) {
      const media = node.closest('audio,video');
      if (media?.mediaKeys || media?.srcObject) continue;
      try {
        const u = new URL(node.href || node.currentSrc || node.src);
        if (['https:', 'http:'].includes(u.protocol) && types.test(u.pathname) &&
            !u.username && !u.password && !excluded(u.hostname) && u.href.length <= 8192) urls.add(u.href);
      } catch { /* Skip malformed or non-file links. */ }
      if (urls.size === 100) break;
    }
    reply({ page: location.origin, urls: [...urls] });
  });
  let pending = false;
  document.addEventListener('click', async event => {
    if (!event.isTrusted || event.defaultPrevented || pending || !settings.enabled || event.button !== 0 || event.ctrlKey || event.shiftKey || event.altKey || event.metaKey) return;
    const a = event.target instanceof Element ? event.target.closest('a[href]') : null;
    if (!a || a.target && a.target !== '_self' || a.hasAttribute('onclick')) return;
    let url;
    try { url = new URL(a.href); } catch { return; }
    if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password || url.href.length > 8192 || !types.test(url.pathname) || excluded(location.hostname.toLowerCase()) || excluded(url.hostname.toLowerCase())) return;
    event.preventDefault(); event.stopImmediatePropagation(); pending = true;
    try {
      const result = await chrome.runtime.sendMessage({ type: 'download', url: url.href });
      if (!result?.accepted) location.assign(url.href);
    } catch { location.assign(url.href); }
    finally { pending = false; }
  }, true);
})();
