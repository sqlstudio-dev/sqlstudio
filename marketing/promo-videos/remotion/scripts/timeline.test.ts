import assert from 'node:assert/strict';
import test from 'node:test';
import {timeline,scripts} from '../src/utils/timeline';
test('75-second silent launch preserves editorial cuts in both languages',()=>{
  for (const lang of ['en','pl'] as const) {
    const cut = timeline('ProductLaunch',lang,{en:{},pl:{}});
    assert.deepEqual(cut.map(s=>s.from),[0,150,300,660,1020,1320,1680,2040]);
    assert.equal(cut.at(-1)?.end,2250);
    assert.ok(cut.every(s=>scripts[lang][s.scene].length));
  }
});
test('a long voice moves the following shot without truncating speech',()=>{
  const cut = timeline('ProductLaunch','en',{en:{intro:{src:'intro.mp3',duration:8}},pl:{}});
  assert.ok(cut[1].from>=240);
  assert.equal(cut[1].from,cut[0].end);
});
