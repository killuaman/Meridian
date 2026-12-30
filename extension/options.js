const videoOverlay = document.querySelector('#videoOverlay');
const enabled = document.querySelector('#enabled'), exclusions = document.querySelector('#exclusions');
chrome.storage.local.get({ videoOverlay: true, enabled: false, exclusions: [] }).then(s => { videoOverlay.checked = s.videoOverlay; enabled.checked = s.enabled; exclusions.value = s.exclusions.join('\n'); });
document.querySelector('#id').textContent = chrome.runtime.id;
document.querySelector('#save').addEventListener('click', async () => {
  const hosts = [...new Set(exclusions.value.split('\n').map(s => s.trim().toLowerCase()).filter(Boolean))];
  if (hosts.some(h => !/^(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)*[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$/.test(h))) { document.querySelector('#status').textContent = 'Enter hostnames, without https:// or paths.'; return; }
  await chrome.storage.local.set({ videoOverlay: videoOverlay.checked, enabled: enabled.checked, exclusions: hosts });
  document.querySelector('#status').textContent = 'Saved';
});
