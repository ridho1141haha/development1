'use strict';
// Local Windows runner. Never select the first available Android device.
const {execFileSync}=require('node:child_process');
const fs=require('node:fs'), path=require('node:path');
const {randomUUID}=require('node:crypto');
const wait=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function run([action,serial,app,out],adb,pause=wait){
  const port=/^127\.0\.0\.1:([1-9]\d{0,4})$/.exec(serial);
  if(!port || +port[1]>65535)throw Error('Explicit WSA loopback port required');
  if(!['probe','capture'].includes(action))throw Error('Expected probe or capture');
  const call=(...args)=>adb(['-s',serial,...args]);
  const shell=(...args)=>String(call('shell',...args)).trim();
  if(String(call('get-state')).trim()!=='device')throw Error('WSA offline');
  const prop=name=>shell('getprop','ro.'+name);
  const model=prop('product.model'), product=prop('product.name');
  const maker=prop('product.manufacturer');
  if(!/^Microsoft( Corporation)?$/i.test(maker) ||
     !/subsystem for android|\bwsa\b/i.test(model+' '+product))
    throw Error('Unverified WSA identity. Stop and review virtual device properties.');
  const abi=prop('product.cpu.abilist').split(',');
  const info={model,product,maker,abi,api:prop('build.version.sdk')};
  if(action==='probe')return info;
  if(!out||!path.isAbsolute(out)||!app||!(/^[A-Za-z][A-Za-z0-9_]*(\.[A-Za-z][A-Za-z0-9_]*)+$/.test(app)))
    throw Error('Expected package ID from APK and absolute private output directory');
  if(!abi.includes('arm64-v8a'))throw Error('ARM64 not advertised');
  if(!shell('pm','path',app).startsWith('package:'))throw Error('Package missing');
  const component=shell('cmd','package','resolve-activity','--brief','-a','android.intent.action.MAIN','-c','android.intent.category.LAUNCHER',app).split(/\r?\n/).at(-1);
  if(!component.startsWith(app+'/') || !/^[.A-Za-z0-9_]+$/.test(component.slice(app.length+1)))throw Error('No verified launcher');
  const started=shell('am','start','-W','-n',component);
  if(!/^Status: ok\s*$/m.test(started))throw Error('Launch not confirmed');
  const foreground=()=>{
    const focus=shell('dumpsys','window').split(/\r?\n/).find(x=>x.includes('mCurrentFocus='));
    if(!focus?.includes(' '+app+'/'))throw Error('Game focus not verified');
  };
  const folder=path.join(out,'WSA-'+randomUUID());
  fs.mkdirSync(folder);
  for(const seconds of [8,15]){
    await pause(seconds===8?8000:7000);
    foreground();
    const png=call('exec-out','screencap','-p');
    foreground();
    if(!Buffer.isBuffer(png)||png.length<32||png.subarray(0,8).toString('hex')!=='89504e470d0a1a0a')
      throw Error('Invalid PNG');
    fs.writeFileSync(path.join(folder,'launch-'+seconds+'s.png'),png,{flag:'wx'});
  }
  const result={...info,app,environment:'WSA',status:'CAPTURED_NEEDS_REVIEW'};
  fs.writeFileSync(path.join(folder,'run.json'),JSON.stringify(result,null,2),{flag:'wx'});
  return {...result,folder};
}
if(require.main===module){
  const adb=args=>execFileSync(process.env.RAVELDIS_ADB||'adb',args,
    {timeout:45000,windowsHide:true,maxBuffer:32*1024*1024,stdio:'pipe'});
  run(process.argv.slice(2),adb).then(r=>console.log(JSON.stringify(r,null,2)))
    .catch(e=>{console.error('BLOCKED:',e.message.split('\n')[0]);process.exitCode=1;});
}
module.exports=run;
