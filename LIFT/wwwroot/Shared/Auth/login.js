"use strict";
(()=>{

  const $ = id => document.getElementById(id);

  /* ----- خط النبض في الخلفية ----- */
  (function(){
    let d = "M0 85";
    [260,760,1260].forEach(b=>{ d += ` H${b} l14 8 l14 -8 H${b+70} l10 10 l16 -76 l18 118 l14 -52 H${b+190} l16 -16 l26 16`; });
    d += " H1600";
    $("trace").setAttribute("d",d); $("sweep").setAttribute("d",d);
  })();

  /* ----- input -> output: كل دائرة تضيء حسب ما يدخله المستخدم ----- */
  const email = $("email"), pw = $("password"), form = $("login-form");
  const circles = [...document.querySelectorAll(".lc")], lf = $("lf");
  const flags = () => {
    const e = email.value.trim();
    return [e.length > 0,                                   // L: كتب الإيميل
            /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(e),           // I: إيميل صحيح
            pw.value.length > 0,                            // F: كتب كلمة المرور
            pw.value.length > 0];                          // T: كلمة مرور بطول كافٍ
  };
  function refresh(){
    const f = flags(), ok = [...f, f.every(Boolean)];       // النقطة الأخيرة = جاهز للدخول
    const cur = ok.indexOf(false);
    circles.forEach((c,i)=>{ c.classList.toggle("done",ok[i]); c.classList.toggle("current",i===cur); });
    lf.style.width = `calc((100% - 40px) * ${cur === -1 ? 1 : cur/4})`;
    $("ecg").style.setProperty("--sweep", ok[4] ? "3.5s" : ok[1] ? "4.8s" : "6s");
  }
  [email,pw].forEach(el=>{ el.addEventListener("input",refresh); el.addEventListener("change",refresh); });
  refresh(); setTimeout(refresh,400);                        // لو المتصفح عبّأ الحقول تلقائياً

  /* ----- النهاية: الدوائر تطير للمنتصف وتتجمع وتكوّن LIFT ----- */
  const overlay = $("overlay"), word = $("word");
  const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
  let ghosts = [];
  async function playLiftFinale(){
    if(reduce) return;
    overlay.classList.add("on");
    await overlay.animate({opacity:[0,1]},{duration:350,fill:"forwards"}).finished;

    const letters = ["L","I","F","T","."];
    const sz = Math.min(96,(innerWidth-48)/6.2), gap = sz*.22, total = 5*sz+4*gap;
    const x0 = (innerWidth-total)/2, y0 = (innerHeight-sz)/2, cx = (innerWidth-sz)/2;

    ghosts = circles.map((c,i)=>{
      const r = c.getBoundingClientRect();
      const g = document.createElement("div"); g.className = "ghost" + (i===4 ? " last" : "");
      g.style.width = g.style.height = sz+"px"; g.style.fontSize = sz*.5+"px";
      g.innerHTML = i===4 ? `<i style="width:${sz*.2}px;height:${sz*.2}px"></i>` : letters[i];
      overlay.appendChild(g);
      g._from = `translate(${r.left}px,${r.top}px) scale(${r.width/sz})`;
      g._row  = `translate(${x0+i*(sz+gap)}px,${y0}px) scale(1)`;
      g._mid  = `translate(${cx}px,${y0}px) scale(.55)`;
      g.style.transform = g._from;
      return g;
    });
    const ease = "cubic-bezier(.65,0,.35,1)";
    await Promise.all(ghosts.map((g,i)=> g.animate({transform:[g._from,g._row]},{duration:800,delay:i*90,easing:ease,fill:"forwards"}).finished));
    await new Promise(r=>setTimeout(r,450));

    word.animate([{opacity:0,letterSpacing:".6em"},{opacity:1,letterSpacing:"-.02em"}],{duration:900,delay:250,easing:"cubic-bezier(.2,.8,.2,1)",fill:"forwards"});
    await Promise.all(ghosts.map((g,i)=>
      g.animate([{transform:g._row,opacity:1},{transform:g._mid,opacity:0}],{duration:700,delay:i*40,easing:"cubic-bezier(.5,0,.75,0)",fill:"forwards"}).finished));
    await new Promise(r=>setTimeout(r,800));
  }


 let busy=false;
 [email,pw].forEach(input=>input.addEventListener('input',()=>{ $(input.id+'-error').textContent='';input.removeAttribute('aria-invalid');$('form-message').hidden=true; }));
 $('toggle-password').addEventListener('click',e=>{const show=pw.type==='password';pw.type=show?'text':'password';e.currentTarget.setAttribute('aria-pressed',String(show));e.currentTarget.setAttribute('aria-label',show?'Hide password':'Show password');});
 form.addEventListener('submit',async e=>{
  e.preventDefault();if(busy)return;email.value=email.value.trim();
  const errors=[[email,!email.value||email.validity.typeMismatch?'Enter a valid email address.':''],[pw,!pw.value?'Enter your password.':'']];
  errors.forEach(([input,text])=>{$(input.id+'-error').textContent=text;input.setAttribute('aria-invalid',String(!!text));});
  const first=errors.find(([,text])=>text);if(first){first[0].focus();return;}
  busy=true;$('sign-in').disabled=true;$('sign-in-status').textContent='Signing in…';
  try{await playLiftFinale();}catch{}HTMLFormElement.prototype.submit.call(form);
 });
 window.addEventListener('pageshow',()=>{busy=false;$('sign-in').disabled=false;$('sign-in-status').textContent='';overlay.getAnimations().forEach(a=>a.cancel());overlay.classList.remove('on');ghosts.forEach(g=>g.remove());ghosts=[];word.getAnimations().forEach(a=>a.cancel());refresh();});

})();
