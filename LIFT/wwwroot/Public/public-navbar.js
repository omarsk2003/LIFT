"use strict";
(() => {
 class LiftNavbar extends HTMLElement {
  connectedCallback() {
   if(this.querySelector('header')) return;
   this.innerHTML = `<header class="masthead"><a class="logo" href="/Public/Landing#top" aria-label="LIFT home">LIFT<span>.</span></a><nav id="public-navigation" aria-label="Main navigation"><a href="/Public/Landing">The story</a><a href="/Public/HowItWorks">How it works</a><a href="/Public/About">About LIFT</a><a href="/Public/Contact">Contact</a></nav><div class="nav-actions"><button class="landing-theme-toggle" type="button" data-theme-toggle><span data-theme-icon aria-hidden="true"></span></button><a class="public-login" href="/Account/Login"><span>Log in</span></a><a class="nav-cta" href="/Account/Register"> Get started</a><button class="public-menu-toggle" type="button" aria-expanded="false" aria-controls="public-navigation" aria-label="Open menu"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M4 6h16M4 12h16M4 18h16"/></svg></button></div></header>`;
   const controller=new AbortController(); this.cleanup=()=>controller.abort();
   const listen=(target,event,fn,options={})=>target.addEventListener(event,fn,{...options,signal:controller.signal});
   const header=this.querySelector('header'),nav=this.querySelector('nav'),toggle=this.querySelector('.public-menu-toggle');
   const mobile=matchMedia('(max-width:1050px)');
   const setOpen=(open,returnFocus=false)=>{
    toggle.setAttribute('aria-expanded',String(open));toggle.setAttribute('aria-label',open?'Close menu':'Open menu');
    nav.classList.toggle('open',open);nav.inert=mobile.matches&&!open;
    if(open) nav.querySelector('a').focus();else if(returnFocus) toggle.focus();
   };
   this.querySelectorAll('nav a').forEach(link=>{if(new URL(link.href).pathname.toLowerCase()===location.pathname.toLowerCase())link.setAttribute('aria-current','page');});
   listen(toggle,'click',()=>setOpen(toggle.getAttribute('aria-expanded')!=='true'));
   listen(nav,'click',event=>{if(event.target.closest('a'))setOpen(false);});
   listen(document,'keydown',event=>{if(event.key==='Escape'&&toggle.getAttribute('aria-expanded')==='true')setOpen(false,true);});
   listen(document,'click',event=>{if(!this.contains(event.target))setOpen(false);});
   listen(this,'focusout',()=>queueMicrotask(()=>{if(!this.contains(document.activeElement))setOpen(false);}));
   listen(mobile,'change',()=>setOpen(false));
   let scrolled=scrollY>=64;
   const updateScroll=()=>{if(!scrolled&&scrollY>=64)scrolled=true;else if(scrolled&&scrollY<=24)scrolled=false;header.dataset.scrolled=String(scrolled);};
   listen(window,'scroll',updateScroll,{passive:true});updateScroll();setOpen(false);
  }
  disconnectedCallback(){this.cleanup?.();}
 }
 customElements.define('lift-navbar',LiftNavbar);
})();
