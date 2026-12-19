// Courtside UI sweep: every page x role x language x phone/desktop size, against a LOCAL web app (npm run dev).
// Flags horizontal overflow, console errors, wrong dir/lang and Hebrew text in English mode.
// Usage: QA_WEB=http://localhost:5173 node tools/qa/ui-sweep.cjs [findings.txt] [screenshot-dir]
const {chromium}=require('playwright');
const fs=require('fs');
const BASE=process.env.QA_WEB||'http://localhost:5173';
const OUT=process.argv[2]||'qa-ui-findings.txt';
const SHOTS=process.argv[3]||null;
const routes=['/','/calendar','/bookings','/hall','/teams','/schedule','/inbox','/stats','/courts','/profile','/admin/payments','/admin/settings','/does-not-exist'];
const roles={admin:['admin@courtside.demo','Demo!Admin2026'],coach:['coach@courtside.demo','Demo!Coach2026'],player:['player@courtside.demo','Demo!Player2026']};
const vps=[[360,640],[390,844],[768,1024],[1280,800]];
(async()=>{
 const b=await chromium.launch(); const findings=[];
 for(const lang of ['he','en']) for(const [role,[em,pw]] of Object.entries(roles)){
  const ctx=await b.newContext({viewport:{width:390,height:844}}); const pg=await ctx.newPage();
  const errs=[]; pg.on('console',m=>{if(m.type()==='error')errs.push(m.text().slice(0,160))}); pg.on('pageerror',e=>errs.push('PAGEERR '+e.message.slice(0,160)));
  await pg.goto(BASE+'/login'); await pg.evaluate(l=>localStorage.setItem('cs_lang',l),lang); await pg.reload();
  await pg.fill('input[type=email]',em); await pg.fill('input[type=password]',pw); await pg.click('button[type=submit]');
  await pg.waitForURL(u=>!u.pathname.startsWith('/login'),{timeout:15000}).catch(()=>findings.push(`${lang}/${role}: login did not navigate`));
  for(const r of routes){ for(const [w,h] of vps){
    await pg.setViewportSize({width:w,height:h}); errs.length=0;
    await pg.goto(BASE+r); await pg.waitForLoadState('load'); await pg.waitForTimeout(1500);
    const m=await pg.evaluate(()=>{const de=document.documentElement; const over=de.scrollWidth-window.innerWidth;
      const txt=document.body.innerText; const heb=(txt.replace(/^עב$/gm,'').match(/[\u0590-\u05FF][\u0590-\u05FF\s"'׳״.,-]{1,40}/g)||[]);
      const wide=[...document.querySelectorAll('body *')].filter(e=>{const r=e.getBoundingClientRect();return r.width>0&&(r.right>window.innerWidth+2||r.left<-2)&&getComputedStyle(e).position!=='fixed'}).slice(0,3).map(e=>e.tagName+'.'+(e.className||'').toString().slice(0,40));
      return {over,heb:heb.slice(0,6),dir:de.dir,lang:de.lang,wide,title:document.title,h1:(document.querySelector('h1')||{}).innerText};});
    const tag=`${lang}/${role} ${r} @${w}`;
    if(m.over>1) findings.push(`${tag}: horizontal overflow ${m.over}px ${JSON.stringify(m.wide)}`);
    if(lang==='en' && m.heb.length) findings.push(`${tag}: Hebrew text in English mode: ${JSON.stringify(m.heb)}`);
    if(lang==='en' && m.dir!=='ltr') findings.push(`${tag}: dir=${m.dir}`);
    if(lang==='he' && m.dir!=='rtl') findings.push(`${tag}: dir=${m.dir}`);
    if(errs.length) findings.push(`${tag}: console errors ${JSON.stringify([...new Set(errs)].slice(0,3))}`);
    if(w===360&&SHOTS) await pg.screenshot({path:`${SHOTS}/${lang}-${role}${r.replace(/\//g,'_')||'_home'}-360.png`,fullPage:false});
  }}
  await ctx.close();
 }
 // anonymous deep links
 const ctx=await b.newContext(); const pg=await ctx.newPage();
 for(const r of ['/admin/settings','/teams/00000000-0000-0000-0000-000000000000','/inbox']){ await pg.goto(BASE+r); await pg.waitForTimeout(1500); findings.push(`INFO anon ${r} -> ${new URL(pg.url()).pathname}`); }
 await b.close(); const uniq=[...new Set(findings)]; const real=uniq.filter(x=>!x.startsWith('INFO')); fs.writeFileSync(OUT, uniq.join('\n')+'\n'); console.log(uniq.join('\n')); console.log(`${routes.length*vps.length*6} page loads, ${real.length} findings`); process.exit(real.length?1:0);
})();
