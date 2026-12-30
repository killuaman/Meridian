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
