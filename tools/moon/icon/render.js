const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const target = process.argv[2];
if (!target) throw new Error('usage: node render.js <output folder>');

(async () => {
    fs.mkdirSync(target, { recursive: true });
    const browser = await chromium.launch();
    const page = await browser.newPage();
    for (const size of [16, 20, 24, 32, 40, 48, 64, 128, 256, 512]) {
        const name = size < 48 ? 'icon-small.svg' : 'icon.svg';
        const svg = fs.readFileSync(path.join(__dirname, name), 'utf8');
        await page.setViewportSize({ width: size, height: size });
        await page.setContent(`<style>*{margin:0}svg{display:block;width:${size}px;height:${size}px}</style>${svg}`);
        await page.screenshot({ path: path.join(target, `${size}.png`), omitBackground: true });
    }
    await browser.close();
})();
