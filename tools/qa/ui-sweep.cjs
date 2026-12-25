// Courtside UI sweep: every page x role x language x phone/desktop size, against a LOCAL web app (npm run dev).
// Flags blank or stuck pages, horizontal overflow, console errors, wrong dir/lang and Hebrew text in English mode.
// Usage: QA_WEB=http://localhost:5173 node tools/qa/ui-sweep.cjs [findings.txt] [screenshot-dir]
const {chromium}=require('playwright');
const fs=require('fs');
const BASE=process.env.QA_WEB||'http://localhost:5173';
const OUT=process.argv[2]||'qa-ui-findings.txt';
const SHOTS=process.argv[3]||null;
const routes=['/','/calendar','/bookings','/hall','/teams','/schedule','/inbox','/stats','/courts','/profile','/admin/payments','/admin/utilization','/admin/users','/admin/audit','/admin/settings','/privacy','/calendar?view=week','/calendar?view=week&date=garbage','/teams/00000000-0000-0000-0000-000000000001','/register','/team','/does-not-exist'];
const roles={admin:['admin@courtside.demo','Demo!Admin2026'],coach:['coach@courtside.demo','Demo!Coach2026'],player:['player@courtside.demo','Demo!Player2026']};
// The demo admin gets a "closed in the demo" note on the users and audit screens. With QA_DB_URL set, a fresh real admin sweeps them too.
const API=process.env.QA_API||'http://localhost:5230/api/v1';
const DB=process.env.QA_DB_URL;
const ownerRoutes=['/admin/users','/admin/audit','/admin/settings','/courts'];
async function createOwner(){
 const email=`ui_admin_${Date.now().toString(36)}@qa.test`,password='Qa!Passw0rd123';
 const r=await fetch(API+'/auth/register',{method:'POST',headers:{'content-type':'application/json'},body:JSON.stringify({fullName:'QA UI Admin',email,password,acceptedPrivacyPolicy:true})});
 if(!r.ok) throw new Error('register '+r.status);
 require('child_process').execFileSync('psql',[DB,'-v','ON_ERROR_STOP=1','-qtc',`UPDATE "Users" SET "Role" = 1 WHERE "Email" = '${email}'`]);
 return [email,password];
}
const vps=[[360,640],[390,844],[768,1024],[1280,800]];
(async()=>{
 if(/onrender\.com|vercel\.app/.test(BASE+API)) throw new Error('This sweep signs in and may write data: run it against a local stack only.');
 if(DB) roles.owner=await createOwner();
 const b=await chromium.launch(); const findings=[];
 // One signed-in context per language x role sweeps in parallel; each has its own storage and error list.
 let loads=0;
 await Promise.all(['he','en'].flatMap(lang=>Object.entries(roles).map(async([role,[em,pw]])=>{
  const ctx=await b.newContext({viewport:{width:390,height:844}}); const pg=await ctx.newPage();
  const errs=[]; pg.on('console',m=>{if(m.type()==='error')errs.push(m.text().slice(0,160))}); pg.on('pageerror',e=>errs.push('PAGEERR '+e.message.slice(0,160)));
  await pg.goto(BASE+'/login'); await pg.evaluate(l=>localStorage.setItem('cs_lang',l),lang); await pg.reload();
  await pg.fill('input[type=email]',em); await pg.fill('input[type=password]',pw); await pg.click('button[type=submit]');
  await pg.waitForURL(u=>!u.pathname.startsWith('/login'),{timeout:15000}).catch(()=>findings.push(`${lang}/${role}: login did not navigate`));
  // '/team' stands for the first team page this role can open.
  await pg.goto(BASE+'/teams'); await pg.waitForTimeout(1500);
  const team=await pg.evaluate(()=>[...document.querySelectorAll('a[href^="/teams/"]')].map(a=>a.getAttribute('href'))[0]||null);
  for(const route of role==='owner'?ownerRoutes:routes){ const r=route==='/team'?team:route; if(!r) continue; for(const [w,h] of vps){ loads++;
    await pg.setViewportSize({width:w,height:h}); errs.length=0;
    await pg.goto(BASE+r); await pg.waitForLoadState('load'); await pg.waitForTimeout(1500);
    const m=await pg.evaluate(()=>{const de=document.documentElement; const over=de.scrollWidth-window.innerWidth;
      const txt=document.body.innerText; const heb=(txt.replace(/^עב$/gm,'').match(/[\u0590-\u05FF][\u0590-\u05FF\s"'׳״.,-]{1,40}/g)||[]);
      const wide=[...document.querySelectorAll('body *')].filter(e=>{const r=e.getBoundingClientRect();return r.width>0&&(r.right>window.innerWidth+2||r.left<-2)&&getComputedStyle(e).position!=='fixed'}).slice(0,3).map(e=>e.tagName+'.'+(e.className||'').toString().slice(0,40));
      return {over,heb:heb.slice(0,6),dir:de.dir,lang:de.lang,wide,empty:!(document.querySelector('main')||{innerText:''}).innerText.trim(),stuck:/^(טוען…|Loading…)$/.test((document.querySelector('main')||{innerText:''}).innerText.trim()),title:document.title,h1:(document.querySelector('h1')||{}).innerText};});
    const tag=`${lang}/${role} ${r} @${w}`;
    if(m.over>1) findings.push(`${tag}: horizontal overflow ${m.over}px ${JSON.stringify(m.wide)}`);
    if(m.empty) findings.push(`${tag}: the page is blank`);
    if(m.stuck) findings.push(`${tag}: still loading after 1.5 s`);
    if(lang==='en' && m.heb.length) findings.push(`${tag}: Hebrew text in English mode: ${JSON.stringify(m.heb)}`);
    if(lang==='en' && m.dir!=='ltr') findings.push(`${tag}: dir=${m.dir}`);
    if(lang==='he' && m.dir!=='rtl') findings.push(`${tag}: dir=${m.dir}`);
    // A made-up team answers 404 by design; the browser logs that request as an error.
    if(r.endsWith('000000000001')) errs.splice(0,errs.length,...errs.filter(e=>!/404/.test(e)));
    if(errs.length) findings.push(`${tag}: console errors ${JSON.stringify([...new Set(errs)].slice(0,3))}`);
    if(w===360&&SHOTS) await pg.screenshot({path:`${SHOTS}/${lang}-${role}${r.replace(/[/?=]/g,'_')||'_home'}-360.png`,fullPage:false});
  }}
  await ctx.close();
 })));
 // anonymous deep links
 const ctx=await b.newContext(); const pg=await ctx.newPage();
 for(const r of ['/admin/settings','/teams/00000000-0000-0000-0000-000000000000','/inbox']){ await pg.goto(BASE+r); await pg.waitForTimeout(1500); findings.push(`INFO anon ${r} -> ${new URL(pg.url()).pathname}`); }
 await b.close(); const uniq=[...new Set(findings)]; const real=uniq.filter(x=>!x.startsWith('INFO')); fs.writeFileSync(OUT, uniq.join('\n')+'\n'); console.log(uniq.join('\n')); console.log(`${loads} page loads, ${real.length} findings`); process.exit(real.length?1:0);
})();
