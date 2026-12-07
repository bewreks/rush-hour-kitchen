// Isolated browser profile: never reads the player's cookies or save.
const { chromium } = require(process.env.RHK_NODE_MODULES + '/playwright');
const fs = require('node:fs');
const path = require('node:path');
(async () => {
  const out = path.resolve('outputs/GAMESUP42-QA'); fs.mkdirSync(out, { recursive: true });
  const browser = await chromium.launch({channel:'chrome',headless:true, args:['--mute-audio']});
  try {
    const context = await browser.newContext({viewport:{width:1366,height:768}});
    const page = await context.newPage();
    const errors = [], failedRequests = [];
    page.on('pageerror', e => errors.push(String(e)));
    page.on('requestfailed', r => failedRequests.push({url:r.url(),error:r.failure()}));
    await page.goto('https://gamesup42.com/hr-game-prototype/#process');
    const fields = await page.locator('form input, form textarea, form select').evaluateAll(nodes => nodes.map(n => ({tag:n.tagName,type:n.type,name:n.name,required:n.required,maxLength:n.maxLength,min:n.min,max:n.max,placeholder:n.placeholder,options:n.options?[...n.options].map(o=>o.text):undefined})));
    fs.writeFileSync(path.join(out,'form-fields.json'),JSON.stringify(fields,null,2));
    errors.length=0; failedRequests.length=0;
    await page.goto('https://bewreks.github.io/rush-hour-kitchen/?audit=gamesup42');
    await page.waitForFunction(()=>window.unityInstance, {timeout:90000});
    await page.waitForTimeout(20000);
    await page.screenshot({path:path.join(out,'anonymous-browser.png')});
    const state = await page.evaluate(()=>({canvas:!!document.querySelector('canvas'),width:document.querySelector('canvas')?.width,height:document.querySelector('canvas')?.height,unityLoaded:!!window.unityInstance,storageKeys:Object.keys(localStorage)}));
    fs.writeFileSync(path.join(out,'browser.json'),JSON.stringify({url:page.url(),freshContext:true,mutedViaLaunchFlag:true,state,errors,failedRequests},null,2));
    console.log(JSON.stringify({state,errors,failedRequests,formFields:fields.length}));
  } finally {await browser.close();}
})().catch(e=>{console.error(e);process.exit(1);});
