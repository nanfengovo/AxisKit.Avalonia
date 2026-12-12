// CI supplies the installed Chrome binary and an isolated playwright-core dependency.
const { chromium } = require("playwright-core");
const assert = require("node:assert/strict");

(async () => {
  const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH });
  try {
    const page = await browser.newPage({ viewport: { width: 1360, height: 970 } });
    const errors = [];
    page.on("pageerror", error => errors.push(error.message));
    page.on("console", message => {
      if (message.type() === "error") {
        console.error(message.text());
        errors.push(message.text());
      }
    });
    await page.goto(process.env.AXIS_GALLERY_URL || "http://127.0.0.1:8765/AxisKit.Avalonia/");
    await page.locator("#loading").waitFor({ state: "detached", timeout: 90000 });
    await page.locator("#out canvas").first().waitFor();
    // Downsample the rendered frame. Hover, timestamp changes and cursor movement
    // must not be mistaken for a successful theme switch.
    const brightness = png => page.evaluate(async data => {
      const image = new Image();
      image.src = "data:image/png;base64," + data;
      await image.decode();
      const canvas = document.createElement("canvas");
      canvas.width = 68;
      canvas.height = 48;
      const ctx = canvas.getContext("2d");
      ctx.drawImage(image, 0, 0, 68, 48);
      const pixels = ctx.getImageData(0, 0, 68, 48).data;
      let total = 0;
      for (let i = 0; i < pixels.length; i += 4) total += pixels[i + 1];
      return total / (pixels.length / 4);
    }, png.toString("base64"));
    // Allow the first frame to paint before checking that the theme switch changes the scene.
    await page.waitForTimeout(1200);
    const dark = await page.screenshot();
    assert(dark.length > 20000, "Empty gallery frame");
    await page.mouse.click(1321, 28);
    await page.waitForTimeout(800);
    const light = await page.screenshot();
    assert(light.length > 20000 && await brightness(dark) < 90 && await brightness(light) > 170, "Theme switch did not repaint");
    assert.deepEqual(errors, []);
  } finally {
    await browser.close();
  }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
