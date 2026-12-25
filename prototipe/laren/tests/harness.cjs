'use strict';
const vm = require('node:vm'), assert = require('node:assert/strict');
// Only enough DOM and canvas for controller assertions. No pixel rendering.
module.exports = function harness(html, scripts, store, base) {
  
  const listeners = {}, elements = new Map();
  let frame, now = 100, net = 0, reads = 0, writes = 0;
  const noop = ()=>{};
  function element(tag='div') {
    return {tagName:tag.toUpperCase(), children:[],dataset:{},style:{},hidden:false,
      classList:{remove:noop,add:noop,toggle:noop},
      replaceChildren(...items){this.children = items;},
      append(...items){this.children.push(...items);},
      removeAttribute(key){delete this[key];},
      after:noop, blur:noop, setPointerCapture:noop, getBoundingClientRect:()=>({width:800,height:500}),
      getContext:()=>new Proxy({},{get:()=>()=>({addColorStop:noop})})};
  }
  for (const [,tag,attrs,id] of html.matchAll(/<(\w+)([^>]*?\bid="([^"]+)"[^>]*)>/g)) {
    assert(!elements.has(id),id);
    elements.set(id,Object.assign(element(tag),{hidden:/\bhidden\b/.test(attrs)}));
  }
  const get = key=>{assert(elements.has(key),key);return elements.get(key);};
  get('slot').value='1';get('stage').value='10';get('name').value='Rahasia';
  const holds = [...html.matchAll(/data-hold="(\w+)"/g)].map(m=>Object.assign(element('button'),{dataset:{hold:m[1]}}));
  const on=(k,cb)=>listeners[k]=cb;
  const doc = {getElementById:get,body:element('body'),addEventListener:on,createElement:element,
    querySelectorAll:s=>s==='[data-hold]'?holds:[],hidden:false};
  const ctx=vm.createContext({document:doc,window:{addEventListener:on,scrollTo:noop},
    requestAnimationFrame:cb=>frame=cb,innerWidth:1050,addEventListener:on,
    localStorage:{getItem:k=>{reads++;return store.get(k)??null;},setItem:(k,v)=>{writes++;store.set(k,v);}},
    location:{protocol:base?'http:':'file:',hash:base?'':'#uji'},performance:{now:()=>now},setTimeout,AbortSignal,fetch:(url,init)=>{net++;if(base)return fetch(base+url,init);throw Error('unexpected fetch');}});
  scripts.forEach((s,i)=>vm.runInContext(s,ctx,{filename:'standalone-'+i+'.js'}));
  const click = id=>get(id).onclick();
  const advance=n=>{while(n--){now+=20;frame(now);}};
  const key=(k,down)=>listeners[down?'keydown':'keyup']({key:k,preventDefault:noop});
  const tap=k=>{key(k,true);advance(2);key(k,false);};
  return {get,click,advance,key,tap,holds,doc,listeners,
    io:()=>[reads,writes],requests:()=>net};
};
