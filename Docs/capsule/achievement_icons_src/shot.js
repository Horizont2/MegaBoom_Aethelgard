const { chromium } = require('playwright');
const fs = require('fs');
(async () => {
  const order = fs.readFileSync('order.txt', 'utf8').trim().split('\n');
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: 300, height: 300 }, deviceScaleFactor: 2 });
  await page.goto('file://' + process.cwd() + '/icons.html');
  fs.mkdirSync('raw', { recursive: true });
  for (const k of order) {
    await page.locator('#' + k).screenshot({ path: `raw/${k}.png` });
  }
  await browser.close();
  console.log('done', order.length);
})();
