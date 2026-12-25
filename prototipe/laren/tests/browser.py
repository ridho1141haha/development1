from pathlib import Path
from playwright.sync_api import sync_playwright
import os,json
ROOT=Path(__file__).resolve().parent.parent
E=ROOT/'evidence';E.mkdir(exist_ok=True)
with sync_playwright() as p:
 b=p.chromium.launch(executable_path=os.environ.get('CHROMIUM') or None,headless=True)
 errors=[]
 desktop=b.new_page(viewport={'width':1280,'height':850});desktop.on('pageerror',lambda e:errors.append(str(e)))
 desktop.set_content((ROOT/'standalone.html').read_text());desktop.screenshot(path=str(E/'desktop-start.png'))
 desktop.locator('#name').fill('Kendi');desktop.locator('#localStart').click();desktop.wait_for_function('state && state.me.name==="Kendi"')
 desktop.screenshot(path=str(E/'desktop-world.png'))
 def go(page, key, condition, timeout=6000):
  page.keyboard.down(key)
  try: page.wait_for_function(condition,timeout=timeout)
  finally: page.keyboard.up(key)
  page.wait_for_timeout(100)
 def target(page,k):
  page.locator('#target').select_option(k)
  assert page.evaluate('document.activeElement.id!=="target"')
 def click(page,label,condition,timeout=5000):
  page.locator('#context').get_by_role('button',name=label,exact=True).click(timeout=timeout)
  page.wait_for_function(condition,timeout=timeout)
 # Ordinary starting human: bridge and physical tools, no learning.
 go(desktop,'a','state.me.x <= -6.85');go(desktop,'w','state.me.z <= -4.6');go(desktop,'d','state.me.x >= -4.2')
 target(desktop,'wick');click(desktop,'Keringkan kain','state.pub.dryUntil > state.t && !state.me.act');click(desktop,'Batu api','state.pub.lit && !state.me.act')
 go(desktop,'d','state.me.x >= -2.15');go(desktop,'w','state.me.z <= -6.1');target(desktop,'panel');click(desktop,'Gosok arang','state.pub.revealed && !state.me.act');click(desktop,'Periksa panel','state.pub.gate');go(desktop,'w','state.me.z <= -9.1');target(desktop,'cache');click(desktop,'Periksa','state.me.earned.cache')
 assert desktop.evaluate('state.me.metrics.manaSpent===0 && !state.me.known && state.enemy.hp===120')
 print('PASS Chromium desktop complete physical expedition, 0 mana, enemy 120 HP, XP',desktop.evaluate('state.me.xp'))
 desktop.screenshot(path=str(E/'desktop-complete.png'))
 mobile=b.new_page(viewport={'width':390,'height':844},is_mobile=True,has_touch=True,device_scale_factor=1);mobile.on('pageerror',lambda e:errors.append(str(e)));mobile.set_content((ROOT/'standalone.html').read_text());mobile.locator('#localStart').tap();mobile.wait_for_function('state && state.me');mobile.screenshot(path=str(E/'mobile-world.png'),full_page=True)
 assert mobile.evaluate('document.documentElement.scrollWidth<=innerWidth')
 cdp=mobile.context.new_cdp_session(mobile);box=mobile.locator('[data-hold="up"]').bounding_box();cdp.send('Input.dispatchTouchEvent',{'type':'touchStart','touchPoints':[{'x':box['x']+box['width']/2,'y':box['y']+box['height']/2,'id':1}]});mobile.wait_for_function('state.me.z<6.4');cdp.send('Input.dispatchTouchEvent',{'type':'touchEnd','touchPoints':[]});mobile.locator('[data-act="jump"]').tap();mobile.wait_for_function('state.me.y>0.05');print('PASS mobile emulation held direction, jump, no horizontal overflow')
 mobile.locator('#leave').tap()
 mobile.locator('#trialInfo').tap()
 mobile.locator('#trialStart').tap()
 mobile.wait_for_function('state && state.me.xp===0')
 assert not mobile.locator('#focusBtn').is_visible()
 mobile.locator('#quick [data-act="interact"]').tap()
 mobile.wait_for_function('state.me.xp===10')
 mobile.locator('#endVisit').tap()
 from urllib.parse import unquote
 report=json.loads(unquote(mobile.locator('#exportTrial').get_attribute('href').split(',',1)[1]))
 assert report['xp']==10 and report['milestones'][0]['key']=='paper-seen'
 assert mobile.evaluate('document.documentElement.scrollWidth<=innerWidth')
 mobile.locator('#anotherTrial').tap()
 mobile.locator('#trialStart').tap()
 mobile.wait_for_function('state && state.me.xp===0')
 print('PASS mobile trial report, fresh next participant')
 # Direct #uji navigation, without a preceding resize or a synthetic blur.
 trial_url=(ROOT/'standalone.html').as_uri()+'#uji'
 for width,height in [(390,844),(844,390),(1024,640)]:
  trial=b.new_page(viewport={'width':width,'height':height},is_mobile=True,has_touch=True)
  trial.on('pageerror',lambda e:errors.append(str(e)))
  trial.goto(trial_url)
  trial.locator('#trialStart').tap()
  trial.wait_for_function('state && state.me')
  for k in ['mentor','wood','bench','panel','watch']:
   trial.evaluate('(key)=>select(key)',k)
   trial.wait_for_function('(key)=>contextKey.startsWith(JSON.stringify([key]).slice(0,-1))',arg=k)
   for selector in ['#world','#touch','#context button:first-child']:
    box=trial.locator(selector).bounding_box()
    assert box and box['y']>=0 and box['y']+box['height']<=height, (width,k,selector,box)
   assert trial.evaluate('scrollY===0 && document.documentElement.scrollWidth<=innerWidth')
  trial.close()
  print('PASS touch layout on initial load',width,height)
 desktop.goto(trial_url)
 desktop.locator('#trialStart').click()
 desktop.locator('#target').focus()
 desktop.locator('#world').click()
 assert desktop.evaluate('document.activeElement.id==="world"')
 desktop.keyboard.press('Space')
 desktop.wait_for_function('state.me.stamina<100')
 desktop.keyboard.press('Escape')
 assert desktop.locator('#helpDialog').is_hidden()
 desktop.keyboard.press('h')
 assert desktop.locator('#helpDialog').is_visible()
 frozen=desktop.evaluate('world.t')
 desktop.wait_for_timeout(500)
 assert desktop.evaluate('world.t')==frozen
 desktop.keyboard.press('Escape')
 desktop.wait_for_function('(t)=>world.t>t',arg=frozen)
 print('PASS target focus, dodge, Escape, local help pause and resume')
 assert not errors,errors;print('PASS browser page errors:',len(errors));b.close()
