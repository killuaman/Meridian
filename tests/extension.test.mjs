import test from 'node:test';
import assert from 'node:assert/strict';
import { validUrl, excluded, eligible } from '../extension/rules.mjs';
test('only bounded http(s) URLs without embedded credentials', () => {
  for (const value of ['file:///x', 'javascript:alert(1)', 'https://u:p@example.com/file.zip', 'blob:https://x/y', 'x', 'https://x/'+ 'a'.repeat(8192)]) assert.equal(validUrl(value), false);
  assert.equal(validUrl('https://example.com/file.zip?token=secret'), true);
});
test('exclusions match exact hosts and subdomains, never lookalikes', () => {
  assert.equal(excluded('https://cdn.example.com/x', ['example.com']), true);
  assert.equal(excluded('https://notexample.com/x', ['example.com']), false);
});
test('interception is opt-in, extension-scoped, and checks source and target', () => {
  const s = {enabled:true, exclusions:['private.example']};
  assert.equal(eligible('https://cdn.example/a.zip','https://public.example',s),true);
  assert.equal(eligible('https://cdn.example/a.zip','https://private.example',s),false);
  assert.equal(eligible('https://private.example/a.zip','https://public.example',s),false);
  assert.equal(eligible('https://cdn.example/a.zip','https://public.example',{...s,enabled:false}),false);
  assert.equal(eligible('https://cdn.example/api/download','https://public.example',s),false);
});

test('player actions work independently of automatic interception and respect exclusions', async t => {
  let listener;
  const sent = [];
  const settings = {enabled:false,videoOverlay:true,exclusions:['private.example']};
  globalThis.chrome = {
    runtime: {
      id:'test', onInstalled:{addListener(){}}, onMessage:{addListener(fn){listener=fn;}},
      async sendNativeMessage(host, payload){sent.push(payload.url);return {accepted:true};}
    },
    contextMenus:{onClicked:{addListener(){}}},
    storage:{local:{async get(defaults){return {...defaults,...settings};}}}
  };
  t.after(()=>{delete globalThis.chrome;});
  await import('../extension/background.js');
  const webm='https://cdn.example/movie.webm?quality=hd';
  const send=(url,source='https://movie.example/')=>new Promise(resolve=>{
    const sender={id:'test',tab:{},frameId:0,url:source};
    assert.equal(listener({type:'video',url},sender,resolve),true);
  });
  assert.equal((await send(webm)).accepted,true);
  for (const url of ['blob:https://movie.example/abc','https://cdn.example/archive.zip','https://private.example/a.mp4','https://cdn.example/live.m3u8'])
    assert.equal((await send(url)).accepted,false);
  assert.equal((await send(webm,'https://sub.private.example/')).accepted,false);
  settings.videoOverlay=false;
  assert.equal((await send(webm)).accepted,false);
  assert.deepEqual(sent,[webm]);
});
