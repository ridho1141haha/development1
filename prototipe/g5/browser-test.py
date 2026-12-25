from playwright.sync_api import sync_playwright
from pathlib import Path
html=Path(__file__).with_name('standalone.html').read_text()
with sync_playwright() as p:
 b=p.chromium.launch(executable_path='/usr/bin/chromium',headless=True,args=['--no-sandbox','--disable-dev-shm-usage'])
 page=b.new_page(viewport={'width':1100,'height':850});errs=[];page.on('pageerror',lambda e:errs.append(str(e)))
 page.set_content(html);page.wait_for_timeout(200);page.locator('#expedition').click()
 def move(keys,condition):
  for k in keys: page.keyboard.down(k)
  page.wait_for_function(condition,timeout=6000)
  for k in keys: page.keyboard.up(k)
 def press(k,condition):
  page.keyboard.press(k);page.wait_for_function(condition,timeout=4000)
 move('w','s.player.z<=-2.4')
 press('2','s.world.wick.dryUntil>s.t&&!s.player.act');press('1','s.world.wick.lit&&!s.player.act')
 move('w','s.player.z<=-4.5');move('d','s.player.x>=2.5')
 page.keyboard.press('q');page.wait_for_function("s.target==='panel'")
 press('3','s.world.panel.revealed&&!s.player.act');press('e','s.world.panel.unlocked')
 page.screenshot(path='/tmp/g5-desktop-complete.png',full_page=True)
 move('aw','s.player.z<=-7.1');press('e',"s.result==='escape'")
 page.locator('#endtitle').wait_for();assert 'ditemukan' in page.locator('#endtitle').inner_text();print('Desktop full expedition:',page.locator('#endtext').inner_text(),page.evaluate('({hp:s.player.hp,enemy:s.enemy.hp,spent:s.stats.manaSpent})'))
 page.locator('#back').click();page.locator('#duel').click();page.locator('#wickinfo').wait_for(state='hidden');page.keyboard.press('Escape');t=page.locator('#clock').inner_text();page.wait_for_timeout(1100);assert t==page.locator('#clock').inner_text();page.locator('#resume').click();assert page.locator('#overlay').is_hidden();print('Duel mode and pause passed')
 mobile=b.new_page(viewport={'width':390,'height':844},is_mobile=True,has_touch=True,device_scale_factor=1);mobile.on('pageerror',lambda e:errs.append(str(e)));mobile.set_content(html);mobile.wait_for_timeout(200);mobile.screenshot(path='/tmp/g5-mobile-start.png',full_page=True);mobile.locator('#expedition').tap();mobile.wait_for_timeout(100);mobile.screenshot(path='/tmp/g5-mobile.png',full_page=True)
 assert mobile.evaluate('document.documentElement.scrollWidth<=innerWidth')
 cdp=mobile.context.new_cdp_session(mobile)
 def touch(pt):cdp.send('Input.dispatchTouchEvent',{'type':'touchStart','touchPoints':[pt]})
 def endtouch():cdp.send('Input.dispatchTouchEvent',{'type':'touchEnd','touchPoints':[]})
 box=mobile.locator('[data-hold="up"]').bounding_box();touch({'x':box['x']+box['width']/2,'y':box['y']+box['height']/2,'id':1});mobile.wait_for_function('s.player.z<=-2.4');endtouch()
 mobile.locator('[data-press="gust"]').tap();mobile.wait_for_function('s.world.wick.dryUntil>s.t&&!s.player.act');mobile.locator('[data-press="ember"]').tap();mobile.wait_for_function('s.world.wick.lit');print('Mobile held movement and two casts passed');assert not errs,errs
 print('JS errors:',len(errs));b.close()
