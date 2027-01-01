// Courtside dialog check: opens every dialog a coach can reach by button, in Hebrew and English, on a phone held both ways (360x640, 640x360),
// against a LOCAL web app. Flags a dialog that leaves the screen, scrolls sideways, has no focus, ignores Escape or shows Hebrew in English mode.
// Usage: QA_WEB=http://localhost:5173 node tools/qa/ui-dialogs.cjs
const {chromium}=require('playwright');const B=process.env.QA_WEB||'http://localhost:5173';
if(/onrender\.com|vercel\.app/.test(B)) throw new Error('Run this against a local stack only.');
(async()=>{let bad=0;const b=await chromium.launch();let n=0;
await Promise.all(['he','en'].map(async lang=>{
 const c=await b.newContext({viewport:{width:360,height:640}});const p=await c.newPage();p.setDefaultTimeout(5000);
 const errs=[];p.on('pageerror',e=>errs.push(e.message));
 await p.goto(B+'/login');await p.evaluate(l=>localStorage.setItem('cs_lang',l),lang);await p.reload();
 await p.fill('input[type=email]','coach@courtside.demo');await p.fill('input[type=password]','Demo!Coach2026');await p.click('button[type=submit]');await p.waitForURL(u=>!u.pathname.startsWith('/login'));
 await p.goto(B+'/teams');await p.waitForSelector('a[href^="/teams/"]');const team=await p.getAttribute('a[href^="/teams/"]','href');
 for(const r of ['/','/calendar','/bookings','/teams',team,'/schedule','/inbox','/profile']){
  await p.goto(B+r);await p.waitForTimeout(1200);
  const tabs=await p.locator('main [role=tab]').count();
  for(let t=0;t<Math.max(1,tabs);t++){
   if(tabs){await p.locator('main [role=tab]').nth(t).click();await p.waitForTimeout(500)}
   const names=[...new Set(await p.locator('main button:visible').evaluateAll(x=>x.filter(e=>!e.disabled&&e.getAttribute('role')!=='tab').map(e=>(e.getAttribute('aria-label')||e.innerText).trim())))].slice(0,14);
   for(const name of names){
    if(!name||/מחיק|הסר|Delete|Remove|Log ?out|Sign out|התנתק|יציאה/i.test(name))continue;
    try{await p.getByRole('button',{name,exact:true}).first().click({timeout:1500})}catch{continue}
    await p.waitForTimeout(350);
    for(const [w,h] of [[360,640],[640,360]]){await p.setViewportSize({width:w,height:h});await p.waitForTimeout(80);
    const d=await p.evaluate(()=>{const e=document.querySelector('dialog[open],[role=dialog]');if(!e)return null;const r=e.getBoundingClientRect();
      return {l:r.left,r:r.right,t:r.top,b:r.bottom,W:innerWidth,H:innerHeight,over:e.scrollWidth-e.clientWidth,focus:e.contains(document.activeElement),txt:e.innerText.slice(0,40),heb:/[\u0590-\u05ff]/.test(e.innerText)}});
    if(d){n++;const broken=(lang==='en'&&d.heb)||d.l<-1||d.r>d.W+1||d.t<-1||d.b>d.H+1||d.over>1||!d.focus;
     if(broken)bad++;console.log(broken?'BAD ':'ok  ',lang,r,t,JSON.stringify(name),w,broken?JSON.stringify(d):'',lang==='en'&&d.heb?'HEB':'')}}
    await p.setViewportSize({width:360,height:640});
    if(await p.locator('dialog[open],[role=dialog]').count()){await p.keyboard.press('Escape');await p.waitForTimeout(200);if(await p.locator('dialog[open],[role=dialog]').count()){bad++;console.log('BAD  no escape',lang,r,name);await p.goto(B+r);await p.waitForTimeout(800)}}
    if(!new URL(p.url()).pathname.startsWith(r)){await p.goto(B+r);await p.waitForTimeout(800)}
   }}}
 if(errs.length){bad++;console.log('BAD errs',lang,errs.slice(0,3))}
}));console.log('dialog checks',n);await b.close();process.exit(bad||!n?1:0)})()
