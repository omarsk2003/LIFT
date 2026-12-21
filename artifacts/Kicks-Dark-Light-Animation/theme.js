/* Apply the existing saved preference synchronously before paint. */
(() => {
  'use strict';
  if(window.KicksTheme)return; // Multiple legacy asset bundles share one controller.
  const system=matchMedia('(prefers-color-scheme: dark)');
  let choice,toggle,applied,transition,reveal,requested,revision=0;
  try{choice=localStorage.getItem('kicks-theme');}catch{}
  if(!['light','dark'].includes(choice))choice=null;
  const theme=()=>choice||(system.matches?'dark':'light');
  function apply(){
    const value=theme(),changed=applied!==value;
    if(document.documentElement.dataset.theme!==value)document.documentElement.dataset.theme=value;
    document.documentElement.style.colorScheme=value;
    if(document.documentElement.dataset.bsTheme!==value)document.documentElement.dataset.bsTheme=value;
    applied=value;
    if(toggle){const ar=document.documentElement.lang.startsWith('ar');toggle.setAttribute('aria-label',ar?'الوضع الداكن':'Dark mode');toggle.title=ar?(value==='dark'?'التبديل إلى الوضع الفاتح':'التبديل إلى الوضع الداكن'):(value==='dark'?'Switch to light mode':'Switch to dark mode');toggle.setAttribute('aria-checked',String(value==='dark'));toggle.querySelector('.theme-label').textContent=ar?(value==='dark'?'داكن':'فاتح'):(value==='dark'?'Dark':'Light');}
    if(changed)dispatchEvent(new CustomEvent('kicks-theme-change',{detail:{theme:value}}));
  }
  function stop(){reveal?.cancel();transition?.skipTransition();reveal=transition=undefined;document.documentElement.removeAttribute?.('data-theme-transition');}
  function commit(value){choice=['light','dark'].includes(value)?value:null;try{if(choice)localStorage.setItem('kicks-theme',choice);else localStorage.removeItem('kicks-theme');}catch{}apply();}
  function set(value){revision++;stop();requested=null;commit(value);}
  async function toggleFrom(button=toggle){
    const next=(requested||theme())==='dark'?'light':'dark',id=++revision;
    stop();requested=next;
    const root=document.documentElement,reduced=matchMedia('(prefers-reduced-motion: reduce)');
    if(!button||button.isConnected===false||document.visibilityState==='hidden'||reduced.matches||typeof document.startViewTransition!=='function'||typeof root.animate!=='function'||!button.getBoundingClientRect){commit(next);requested=null;return;}
    const {left,top,width,height}=button.getBoundingClientRect(),x=left+width/2,y=top+height/2;
    const radius=Math.hypot(Math.max(x,innerWidth-x),Math.max(y,innerHeight-y));
    root.setAttribute('data-theme-transition','');
    let current;const reduce=()=>{if(reduced.matches&&id===revision)stop();};
    reduced.addEventListener?.('change',reduce);
    try{
      current=document.startViewTransition(()=>{if(id===revision)commit(next);});transition=current;
      void current.finished.catch(()=>{});await current.ready;
      if(id!==revision)return;
      if(reduced.matches||button.isConnected===false){current.skipTransition();return;}
      reveal=root.animate({clipPath:[`circle(0px at ${x}px ${y}px)`,`circle(${radius}px at ${x}px ${y}px)`]},{duration:700,easing:'ease-in-out',pseudoElement:'::view-transition-new(root)'});
      await reveal.finished;await current.finished;
    }catch{current?.skipTransition();if(id===revision)commit(next);}
    finally{reduced.removeEventListener?.('change',reduce);if(id===revision){stop();requested=null;}}
  }
  apply();window.KicksTheme={set,get:theme,toggleFrom};
  addEventListener('pagehide',()=>{revision++;stop();requested=null;});
  function mount(){
    if(document.querySelector('#theme, #themeBtn'))return;
    const target=document.querySelector('[data-theme-control]')||document.querySelector('#mainNavbar, .dash-top, .auth-top');
    if(!target)return; // Approved campaign/auth controls use the same API.
    toggle=document.createElement('button');toggle.type='button';toggle.className='theme-toggle ku-theme';toggle.setAttribute('role','switch');
    toggle.innerHTML='<span class="ku-theme-track" aria-hidden="true"><svg class="ku-icon ku-theme-sun" viewBox="0 0 24 24"><circle cx="12" cy="12" r="4"/><path d="M12 2v2m0 16v2M2 12h2m16 0h2M5 5l1.5 1.5m11 11L19 19M5 19l1.5-1.5m11-11L19 5"/></svg><svg class="ku-icon ku-theme-moon" viewBox="0 0 24 24"><path d="M20 15.4A8.4 8.4 0 0 1 8.6 4a8.4 8.4 0 1 0 11.4 11.4Z"/></svg><span class="ku-theme-thumb"></span></span><span class="theme-label ku-visually-hidden"></span>';
    toggle.addEventListener('click',()=>toggleFrom(toggle));
    target.append(toggle);apply();
  }
  if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',mount,{once:true});else mount();
  new MutationObserver(apply).observe(document.documentElement,{attributes:true,attributeFilter:['lang']});
  system.addEventListener('change',()=>{if(!choice)apply();});
  addEventListener('storage',e=>{if(e.key!=='kicks-theme'&&e.key!==null)return;revision++;stop();requested=null;choice=['light','dark'].includes(e.newValue)?e.newValue:null;apply();});
})();
