export const supported = /\.(zip|7z|rar|gz|tar|iso|exe|msi|pdf|mp4|mkv|webm|mp3|flac|wav)$/i;
export function validUrl(value) {
  if (typeof value !== 'string' || value.length > 8192) return false;
  try { const u = new URL(value); return ['http:', 'https:'].includes(u.protocol) && !u.username && !u.password; } catch { return false; }
}
export function excluded(url, hosts = []) {
  try { const h = new URL(url).hostname.toLowerCase(); return hosts.some(x => h === x || h.endsWith('.' + x)); } catch { return true; }
}
export function eligible(url, page, settings) {
  return settings.enabled === true && validUrl(url) && validUrl(page) && !excluded(url, settings.exclusions) && !excluded(page, settings.exclusions) && supported.test(new URL(url).pathname);
}
