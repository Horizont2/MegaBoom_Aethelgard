const { chromium } = require('playwright');
(async () => {
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 1100, height: 600 }, deviceScaleFactor: 2 });
  await page.goto('file://' + process.cwd() + '/icons.html');
  for (const k of ['merchant','hunt']) await page.locator('#' + k).screenshot({ path: k + '.png', omitBackground: true });
  await browser.close();
  console.log('done');
})();
