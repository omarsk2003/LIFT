"use strict";
(()=>{



  /* خطوات: كل واحدة = حقل. pos = مكانها على المسار (% من اللوحة)، side = مكان الكبسولة */
  const STEPS = [
    {k:"name",  label:"Name",     desc:"Who you are",        pos:[12,80], side:"top"},
    {k:"email", label:"Email",    desc:"Where we reach you", pos:[16,56], side:"top"},
    {k:"pw",    label:"Password", desc:"Keep it safe",       pos:[20,32], side:"top"},
    {k:"pw2",   label:"Confirm",  desc:"Type it once more",  pos:[80,14], side:"top"},
    {k:"terms", label:"Terms",    desc:"Read and agree",     pos:[84,58], side:"bottom"}
  ];
  const PTS = [[3,80],[12,80],[26,80],[26,56],[16,56],[8,56],[8,32],[20,32],[50,32],[50,14],[80,14],[92,14],[92,58],[84,58],[74,58]];
  const NODE_IDX = [1,4,7,10,13];

  const $ = id => document.getElementById(id);
  const map = $("map"), fillp = $("fillp");
  const num = i => String(i+1).padStart(2,"0");
  const glow = $("glow"), ecg = $("ecg"); let doneCount = 0;

  /* بناء العقد على المسار + الشريط الصغير */
  STEPS.forEach((s,i)=>{
    const n = document.createElement("div");
    n.className = "node"; n.style.left = s.pos[0]+"%"; n.style.top = s.pos[1]+"%";
    n.innerHTML = `<div class="mk" data-i="${i}"></div>
      <div class="chip ${s.side}"><div class="t">${s.label} <b>${num(i)}</b></div><div class="d">${s.desc}</div></div>`;
    map.appendChild(n);
    const li = document.createElement("li");
    li.innerHTML = `<div class="mk" data-i="${i}"><span>${i+1}</span></div><span class="lb">${s.label}</span>`;
    $("rail").querySelector("ol").appendChild(li);
  });
  const nodes = [...document.querySelectorAll(".node")], lis = [...document.querySelectorAll(".rail li")];

  /* رسم المسار بالبكسل الحقيقي */
  let cum = [], total = 0;
  function layout(){
    const W = map.clientWidth, H = map.clientHeight; if(!W) return;
    $("svg").setAttribute("viewBox",`0 0 ${W} ${H}`);
    const P = PTS.map(([x,y])=>[x*W/100, y*H/100]);
    const d = "M"+P.map(p=>p.join(" ")).join(" L ");
    $("base").setAttribute("d",d); fillp.setAttribute("d",d);
    cum = [0]; for(let i=1;i<P.length;i++) cum[i] = cum[i-1] + Math.hypot(P[i][0]-P[i-1][0], P[i][1]-P[i-1][1]);
    total = cum[cum.length-1];
    fillp.style.strokeDasharray = total;
    fillp.style.strokeDashoffset = total - (fillp._target ?? 0);
  }
  new ResizeObserver(layout).observe(map);

  /* التحقق: كل خطوة input -> true أو رسالة خطأ */
  const rules = {
    name:  () => $("name").value.trim().length >= 2 || "Enter your full name.",
    email: () => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test($("email").value) || "Enter a valid email address.",
    pw:    () => $("pw").value.length >= 8 || "Use at least 8 characters.",
    pw2:   () => ($("pw2").value.length > 0 && $("pw2").value === $("pw").value) || "Passwords don't match.",
    terms: () => $("terms").checked || "Accept the terms to continue."
  };
  const touched = {}, keys = STEPS.map(s=>s.k);
  const wrap = k => document.querySelector(`[data-key="${k}"]`);
  const professional = $("professional-fields");
  const specialty = $("Professional_Specialty");
  const specialties = {
    coach: ["Strength & muscle building", "Weight management & general fitness", "Football performance & conditioning", "Multi-sport performance & conditioning"],
    nutritionist: ["Muscle-building & everyday nutrition", "Weight-management nutrition", "Sports nutrition", "Balanced everyday nutrition"]
  };
  const savedSpecialties = { [document.querySelector('[name="AccountType"]:checked').value]: specialty.dataset.selected || specialty.value };
  let previousRole = null;
  function updateRole(){
    const role = document.querySelector('[name="AccountType"]:checked').value;
    if (previousRole) savedSpecialties[previousRole] = specialty.value;
    previousRole = role;
    const specialist = role !== "client";
    document.body.dataset.accountType = role;
    $("registration-title").textContent = role === "coach" ? "Turn your coaching into progress." : role === "nutritionist" ? "Make better nutrition possible." : "Make room for your progress.";
    $("registration-kicker").textContent = specialist ? "Join the LIFT team" : "Your next chapter";
    professional.hidden = professional.disabled = !specialist;
    $("client-google").hidden = specialist;
    $("client-google").querySelectorAll('button').forEach(button => {
      if (button.dataset.originalDisabled === undefined) button.dataset.originalDisabled = String(button.disabled);
      button.disabled = specialist || button.dataset.originalDisabled === 'true';
    });
    specialty.replaceChildren(new Option("Select your specialty", ""), ...(specialties[role] || []).map(value => new Option(value, value)));
    specialty.value = savedSpecialties[role] || "";
    $("registration-description").textContent = specialist
      ? `Submit your ${role === "coach" ? "coaching" : "nutrition"} profile and PDF certificates. Your account activates after admin approval.`
      : "You'll enter the Free Plan dashboard right after creating your account.";
    $("submit").textContent = specialist ? "Submit application" : "Create account and continue";
    refresh();
  }
  document.querySelectorAll('[name="AccountType"]').forEach(input => input.addEventListener('change', updateRole));
  $("Professional_Certificates").addEventListener('change', event => {
    const files = [...event.target.files];
    $("certificate-selection").textContent = files.length ? files.map(file => file.name).join(' · ') : 'No certificates selected';
    $("certificate-error").textContent = '';
  });

  function refresh(){
    const res = keys.map(k => rules[k]());
    const ok = res.map(r => r === true);
    keys.forEach((k,i)=>{
      const w = wrap(k);
      w.classList.toggle("valid", ok[i]); $(k).setAttribute("aria-invalid",String(!ok[i] && !!touched[k]));
      w.classList.toggle("invalid", !ok[i] && !!touched[k]);
      w.querySelector(".msg").textContent = (!ok[i] && touched[k]) ? res[i] : "";
    });
    const done = ok.filter(Boolean).length, cur = ok.indexOf(false);
    document.querySelectorAll(".mk").forEach(m=>{
      const i = +m.dataset.i; m.classList.toggle("done", ok[i]); m.classList.toggle("current", i===cur);
    });
    nodes.forEach((n,i)=>{ n.classList.toggle("done",ok[i]); n.classList.toggle("current",i===cur); });
    lis.forEach((l,i)=> l.classList.toggle("current", i===cur));
    $("rf").style.width = `calc((100% - 30px) * ${cur===-1 ? 1 : cur/4})`;
    fillp._target = cur===-1 ? total : (cum[NODE_IDX[cur]] ?? 0);
    fillp.style.strokeDashoffset = total - fillp._target;
    $("pos").textContent = `${num(cur===-1 ? 4 : cur)} / 05`;
    $("count").textContent = done===5 ? "All set" : `${done} of 5 done`;
    doneCount = done;
    const gp = cur===-1 ? [50,50] : STEPS[cur].pos;          // الضوء يتبع الخطوة الحالية
    glow.style.left = gp[0]+"%"; glow.style.top = gp[1]+"%";
    ecg.style.transform = `scaleY(${.12 + done/5*.88})`;      // النبض يقوى مع التقدم
    ecg.style.opacity = .1 + done/5*.4;
  }
  keys.forEach(k=>{
    const el = $(k);
    el.addEventListener("input",()=>{ touched[k]=true; if(k==="pw" && $("pw2").value) touched.pw2=true; refresh(); });
    el.addEventListener("change",()=>{ touched[k]=true; refresh(); });
    el.addEventListener("blur",()=>{ touched[k]=true; refresh(); });
  });
  document.querySelectorAll(".eye").forEach(b=>b.addEventListener("click",()=>{
    const i = $(b.dataset.target), show = i.type==="password";
    i.type = show ? "text" : "password"; b.setAttribute("aria-pressed",String(show)); b.setAttribute("aria-label", show ? "Hide password" : "Show password");
  }));
  layout(); updateRole();

  /* نبضات ضوء تمشي على الجزء المضاء من المسار + حركة خفيفة للشبكة */
  const reduce = matchMedia("(prefers-reduced-motion: reduce)").matches;
  const NS = "http://www.w3.org/2000/svg";
  const pulses = [0,1,2].map(()=>{ const c = document.createElementNS(NS,"circle"); c.setAttribute("r",4.5); c.setAttribute("class","pulse"); c.style.opacity = 0; $("pulses").appendChild(c); return c; });
  if(!reduce){
    const t0 = performance.now();
    (function tick(now){
      const span = fillp._target || 0;
      if(map.clientWidth && span > 40){
        const speed = 80 + doneCount*30;
        pulses.forEach((c,k)=>{
          const pos = ((now-t0)/1000*speed + k*span/3) % span;
          const pt = $("base").getPointAtLength(pos);
          c.setAttribute("cx",pt.x); c.setAttribute("cy",pt.y);
          c.style.opacity = Math.min(1, Math.min(pos, span-pos)/40);
        });
      } else pulses.forEach(c => c.style.opacity = 0);
      requestAnimationFrame(tick);
    })(t0);
    addEventListener("pointermove",e=>{
      const x = (e.clientX/innerWidth-.5)*24, y = (e.clientY/innerHeight-.5)*24;
      $("bgGrid").style.transform = `translate(${-x}px,${-y}px)`;
    });
  }

  /* ---------- النهاية: الدوائر تتجمع وتكوّن LIFT ---------- */
  let busy=false;
 $('form').addEventListener('submit',e=>{
   e.preventDefault();if(busy)return;
   $('name').value=$('name').value.trim();$('email').value=$('email').value.trim();
   keys.forEach(k=>touched[k]=true);refresh();
   const invalid=keys.find(k=>rules[k]()!==true);
   if(invalid){$(invalid).focus();return;}
   if (!professional.disabled) {
     if (!$('form').reportValidity()) return;
     const files = $('Professional_Certificates').files;
     const fileError = files.length < 1 || files.length > 5 || [...files].some(file => !/\.pdf$/i.test(file.name) || file.size > 10485760);
     $('certificate-error').textContent = fileError ? 'Upload 1–5 PDF certificates, up to 10 MB each.' : '';
     if (fileError) { $('Professional_Certificates').focus(); return; }
   }
   busy=true;launch().catch(()=>HTMLFormElement.prototype.submit.call($('form')));
 });

  async function launch(){
    $("submit").disabled = true;
    if(matchMedia("(prefers-reduced-motion: reduce)").matches){ HTMLFormElement.prototype.submit.call($("form")); return; }
    const ov = $("overlay"), word = $("word");
    ov.classList.add("on");
    await ov.animate({opacity:[0,1]},{duration:180,fill:"forwards"}).finished;

    const letters = ["L","I","F","T","."];
    const sz = Math.min(96,(innerWidth-48)/6.2), gap = sz*.22, total5 = 5*sz+4*gap;
    const x0 = (innerWidth-total5)/2, y0 = (innerHeight-sz)/2, cx = (innerWidth-sz)/2;
    const vis = i => [...document.querySelectorAll(`.mk[data-i="${i}"]`)].find(m=>m.getClientRects().length);

    const ghosts = STEPS.map((_,i)=>{
      const r = vis(i).getBoundingClientRect();
      const g = document.createElement("div"); g.className = "ghost";
      g.style.width = g.style.height = sz+"px";
      g.innerHTML = `<b class="tick" style="font-size:${sz*.4}px">✓</b><b class="ltr" style="font-size:${sz*.55}px;opacity:0">${letters[i]}</b>`;
      if(i===4) g.style.background = "var(--lime)";
      ov.appendChild(g);
      g._from = `translate(${r.left}px,${r.top}px) scale(${r.width/sz})`;
      g._row  = `translate(${x0+i*(sz+gap)}px,${y0}px) scale(1)`;
      g._mid  = `translate(${cx}px,${y0}px) scale(.55)`;
      g.style.transform = g._from;
      return g;
    });

    const ease = "cubic-bezier(.65,0,.35,1)";
    await Promise.all(ghosts.map((g,i)=>{
      g.querySelector(".tick").animate({opacity:[1,0]},{duration:240,delay:80+i*40,fill:"forwards"});
      g.querySelector(".ltr").animate({opacity:[0,1]},{duration:240,delay:120+i*40,fill:"forwards"});
      return g.animate({transform:[g._from,g._row]},{duration:420,delay:i*40,easing:ease,fill:"forwards"}).finished;
    }));
    await new Promise(r=>setTimeout(r,120));

    word.animate([{opacity:0,letterSpacing:".7em"},{opacity:1,letterSpacing:".04em"}],
      {duration:380,delay:100,easing:"cubic-bezier(.2,.8,.2,1)",fill:"forwards"});
    await Promise.all(ghosts.map((g,i)=>
      g.animate([{transform:g._row,opacity:1},{transform:g._mid,opacity:0}],
        {duration:300,delay:i*20,easing:"cubic-bezier(.5,0,.75,0)",fill:"forwards"}).finished));

    await new Promise(r=>setTimeout(r,220));
    HTMLFormElement.prototype.submit.call($("form"));
  }

 const termsDialog=$('terms-dialog');$('open-terms').addEventListener('click',()=>termsDialog.showModal());termsDialog.querySelectorAll('[data-close-dialog]').forEach(b=>b.addEventListener('click',()=>termsDialog.close()));
 window.addEventListener('pageshow',()=>{busy=false;const ov=$('overlay');ov.getAnimations().forEach(a=>a.cancel());ov.classList.remove('on');ov.querySelectorAll('.ghost').forEach(g=>g.remove());$('word').getAnimations().forEach(a=>a.cancel());$('submit').disabled=false;refresh();});
})();
