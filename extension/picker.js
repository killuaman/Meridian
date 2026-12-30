import { validUrl, excluded, supported } from './rules.mjs';
const status = document.querySelector('p');
const review = document.querySelector('#review');
document.querySelector('#settings').onclick = () => chrome.runtime.openOptionsPage();
async function show() {
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  const { page, urls } = await chrome.tabs.sendMessage(tab.id, { type: 'list' }, { frameId: 0 });
  const { exclusions } = await chrome.storage.local.get({ exclusions: [] });
  if (!validUrl(page) || excluded(page, exclusions)) throw Error();
  const selected = new Set();
  const section = document.querySelector('section');
  for (const url of urls) {
    if (!validUrl(url) || excluded(url, exclusions)) continue;
    const u = new URL(url);
    if (!supported.test(u.pathname)) continue;
    const label = document.createElement('label');
    const box = document.createElement('input');
    box.type = 'checkbox';
    box.onchange = () => {
      if (box.checked) selected.add(url); else selected.delete(url);
      review.disabled = !selected.size;
    };
    const host = document.createElement('small');
    host.textContent = u.host;
    label.append(box, u.pathname.split('/').pop(), host);
    section.append(label);
  }
  status.textContent = section.childElementCount ? 'Select files you have permission to download.' : 'No supported direct links found.';
  review.onclick = async () => {
    review.disabled = true;
    const list = [...selected];
    section.replaceChildren();
    status.textContent = 'Confirm each file in Meridian.';
    try {
      const count = await chrome.runtime.sendMessage({ type: 'review', page, urls: list });
      status.textContent = count + ' of ' + list.length + ' queued.';
    } catch { status.textContent = 'Connection failed. Check native registration.'; }
  };
}
show().catch(() => { status.textContent = 'Open a permitted webpage and reload it to check direct links.'; });
