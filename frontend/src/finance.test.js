import test from 'node:test';import assert from 'node:assert/strict';import{toCents,summarize}from'./finance.js';
test('exact decimal cents',()=>{assert.equal(toCents('0.29'),29);assert.equal(toCents('12.3'),1230);assert.equal(toCents('12'),1200);});
test('invalid amounts',()=>{for(const v of ['0','-1','0.001','1e2','abc'])assert.throws(()=>toCents(v));});
test('summary and category totals',()=>{assert.deepEqual(summarize([{kind:'income',amountCents:1000},{kind:'expense',category:'Food',amountCents:250},{kind:'expense',category:'Food',amountCents:50}]),{income:1000,expense:300,balance:700,categories:[['Food',300]]});});
