(() => {
  const launcher = document.querySelector('.lifty-launcher');
  const panel = document.getElementById('lifty-help');
  if (!launcher || !panel) return;
  const main = document.querySelector('main');
  const thread = panel.querySelector('.lifty-thread');
  const form = panel.querySelector('form');
  const input = panel.querySelector('#lifty-question');
  let conversationId = null;
  let busy = false;
  const visible = el => !!el.getClientRects().length && !el.closest('[hidden]');
  const controls = () => [...main.querySelectorAll('button,a,input:not([type=hidden]),select,textarea')].filter(visible).map(el => ({el, label: (el.labels?.[0]?.textContent || el.getAttribute('aria-label') || el.textContent || el.getAttribute('placeholder') || '').trim().replace(/\s+/g,' ').slice(0,90)})).filter(x => x.label).slice(0,35);
  const title = main.querySelector('h1')?.textContent.trim() || 'Client workspace';
  panel.querySelector('[data-lifty-page]').textContent = `Helping you with ${title}`;
  function say(text, role = 'assistant') {
    const p = document.createElement('p'); p.className = `lifty-${role}`; p.textContent = text; thread.append(p); thread.scrollTop = thread.scrollHeight;
    return p;
  }
  function close() { panel.hidden = true; launcher.setAttribute('aria-expanded','false'); launcher.focus(); }
  launcher.addEventListener('click', () => { panel.hidden = !panel.hidden; launcher.setAttribute('aria-expanded', String(!panel.hidden)); if (!panel.hidden) input.focus(); });
  panel.querySelector('[data-lifty-close]').addEventListener('click',close);
  panel.addEventListener('keydown', e => { if (e.key === 'Escape') close(); });
  function show(target) {
    close();
    target.scrollIntoView({behavior:matchMedia('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth',block:'center'});
    target.classList.add('lifty-highlight');
    const previous = target.getAttribute('tabindex');
    if (!target.matches('a,button,input,select,textarea')) target.tabIndex = -1;
    target.focus({preventScroll:true});
    setTimeout(() => { target.classList.remove('lifty-highlight'); if (previous === null) target.removeAttribute('tabindex'); }, 5000);
  }
  function showButtons(items) {
    const row = document.createElement('div'); row.className = 'lifty-locations';
    items.filter((item,index,all) => all.findIndex(x => x.label === item.label) === index).slice(0,3).forEach(({el,label}) => { const b = document.createElement('button'); b.type='button'; b.textContent=`Show me where: ${label}`; b.addEventListener('click',() => show(el)); row.append(b); });
    thread.append(row); thread.scrollTop=thread.scrollHeight;
  }
  const destinations = globalThis.LiftyDestinations;
  function destinationUrl(target) {
    const url = new URL(form.action, location.href);
    url.pathname = url.pathname.replace(/\/PageHelp\/?$/i, `/${target.page}`);
    url.search = '';
    url.searchParams.set('liftyTarget', target.key);
    return url;
  }
  function highlightDestination(target) {
    // Only this explicit, read-only UI opener is allowed; never submit a form.
    if (target.open === '#add-progress') main.querySelector(target.open)?.click();
    requestAnimationFrame(() => {
      const element = target.selectors.map(selector => main.querySelector(selector)).find(el => el && visible(el));
      if (element) show(element);
    });
  }
  function showDestinations(question) {
    const matches = destinations?.find(question) || [];
    if (!matches.length) return false;
    const row = document.createElement('div'); row.className = 'lifty-locations';
    matches.forEach(target => {
      const link = document.createElement('a');
      link.textContent = `Show me where: ${target.label}`;
      link.href = destinationUrl(target).href;
      link.addEventListener('click', event => {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        if (new URL(link.href).pathname.toLowerCase() === location.pathname.replace(/\/$/, '').toLowerCase()) {
          event.preventDefault(); highlightDestination(target);
        }
      });
      row.append(link);
    });
    thread.append(row); return true;
  }
  const arrival = new URL(location.href);
  const destination = destinations?.targets.find(target => target.key === arrival.searchParams.get('liftyTarget'));
  if (destination && destinationUrl(destination).pathname.toLowerCase() === location.pathname.replace(/\/$/, '').toLowerCase()) {
    highlightDestination(destination);
    arrival.searchParams.delete('liftyTarget');
    history.replaceState(history.state, '', arrival);
  }
  say(`Hi! Ask me about ${title}, or choose a control below. I can explain the page and show you where to go.`);
  const suggestions = panel.querySelector('.lifty-suggestions');
  controls().slice(0,4).forEach(({el,label}) => { const b=document.createElement('button'); b.type='button'; b.textContent=label; b.addEventListener('click',() => {say(`You can use “${label}” on this page. Select “Show me where” to highlight it, then activate the control yourself.`); showButtons([{el,label}]);}); suggestions.append(b); });
  form.addEventListener('submit', async e => {
    e.preventDefault(); if (busy || !input.value.trim()) return;
    const question=input.value.trim(); say(question,'user'); input.value=''; busy=true;
    const submit=form.querySelector('[type=submit]'); submit.disabled=true;
    const pending=say('Thinking…');
    const items=controls();
    const context = `Page: ${title}. Description: ${main.querySelector('header p:last-child')?.textContent || ''}. Visible controls: ${items.map(x=>x.label).join('; ')}`.slice(0,1200);
    const data=new FormData(); data.set('question',question); data.set('pageContext',context); data.set('__RequestVerificationToken',form.querySelector('[name=__RequestVerificationToken]').value); if(conversationId) data.set('conversationId',conversationId);
    try {
      const response=await fetch(form.action,{method:'POST',body:data,headers:{'Accept':'application/json'}});
      if (!(response.headers.get('content-type') || '').includes('application/json')) throw new Error('Your session may have expired. Refresh the page and try again.');
      const result=await response.json(); if(!response.ok) throw new Error(result.error || 'Help is unavailable. Please try again.');
      conversationId=result.conversationId; pending.textContent=result.reply;
      const words = question.toLowerCase().match(/[a-z]{3,}/g) || [];
      const ranked=items.map(x=>({...x,score:words.filter(w=>x.label.toLowerCase().includes(w)).length})).filter(x=>x.score>0).sort((a,b)=>b.score-a.score);
      if (!showDestinations(question)) showButtons(ranked);
    } catch(error) { pending.textContent=error.message; showDestinations(question); }
    finally {busy=false;submit.disabled=false;thread.scrollTop=thread.scrollHeight;}
  });
})();

