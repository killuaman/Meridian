import { validUrl, excluded, eligible } from './rules.mjs';
const host = 'org.meridian.downloads';
chrome.runtime.onInstalled.addListener(() => {
  chrome.contextMenus.create({ id: 'meridian', title: 'Download with Meridian', contexts: ['link'], targetUrlPatterns: ['http://*/*', 'https://*/*'] });
});
chrome.action.onClicked.addListener(() => chrome.runtime.openOptionsPage());
async function send(url) {
  try { return await chrome.runtime.sendNativeMessage(host, { type: 'download', url }); }
  catch { return { accepted: false, status: 'unavailable' }; }
}
chrome.runtime.onMessage.addListener((message, sender, reply) => {
  if (message?.type !== 'download' || sender.id !== chrome.runtime.id || !sender.tab || sender.frameId !== 0) return false;
  (async () => {
    const settings = await chrome.storage.local.get({ enabled: false, exclusions: [] });
    if (!eligible(message.url, sender.url, settings)) return reply({ accepted: false, status: 'unsupported' });
    reply(await send(message.url));
  })().catch(() => reply({ accepted: false, status: 'unavailable' }));
  return true;
});
chrome.contextMenus.onClicked.addListener(async (info, tab) => {
  const settings = await chrome.storage.local.get({ exclusions: [] });
  if (info.menuItemId !== 'meridian' || !validUrl(info.linkUrl) || excluded(info.linkUrl, settings.exclusions) || excluded(tab?.url ?? info.pageUrl, settings.exclusions)) return;
  const result = await send(info.linkUrl);
  // A manual action never navigates a tab without asking. Badge signals failure.
  await chrome.action.setBadgeText({ text: result.accepted ? '' : '!', tabId: tab.id });
  await chrome.action.setTitle({ title: result.accepted ? 'Queued in Meridian' : 'Not queued. Open Meridian or use the normal browser download.', tabId: tab.id });
});
