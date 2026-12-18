// Virtual desktops: the previous / next keys everywhere, and on niri (__demoNiri: Niri.Desktops through the Control
// Deck state) a card per workspace, grouped by screen, that focuses the workspace by its id.
const { test, expect } = require('@playwright/test');

async function show(page, niri, size = { w: 6, h: 6 }, { options = {}, cameras, transport } = {}) {
  await page.addInitScript(([niri, transport]) => {
    window.__demoOs = 'linux'; window.__demoNiri = niri;
    if (transport) window.__demoTransport = transport;
  }, [niri, transport]);
  await page.goto('/panel/style.css');
  await page.evaluate(([size, options, cameras]) => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [], ...(cameras ? { cameras } : {}),
      pages: [{ id: 'desks', title: 'Desks', widgets: [{ id: 'desks', type: 'desktops', x: 0, y: 0, ...size, options }] }] }));
  }, [size, options, cameras]);
  await page.goto('/panel/');
  // the demo answers inside the page, through its own fetch: what the widget asked for, by its query
  await page.evaluate(() => {
    window.deskCommands = [];
    const original = window.fetch;
    window.fetch = (url, init) => {
      if (String(url).includes('/controls/command/desktop')) window.deskCommands.push(Object.fromEntries(new URL(url, location.href).searchParams));
      return original(url, init);
    };
  });
  return page.locator('.w-desktops');
}

test('without a workspace list the widget keeps only its two keys, stacked as before', async ({ page }) => {
  const widget = await show(page, false);
  await expect(widget.locator('.deck-desks-nav .deck-button')).toHaveCount(2);
  await page.waitForTimeout(1500); // a state has arrived
  await expect(widget.locator('.deck-desk')).toHaveCount(0);
  await expect(widget).not.toHaveClass(/deck-has-desks/);
  await expect(widget.locator('.deck-desks-nav')).toHaveCSS('flex-direction', 'column');
});

test('on niri each workspace is a card by screen, and a tap focuses it', async ({ page }) => {
  const widget = await show(page, true);
  const cards = widget.locator('.deck-desk');
  await expect(cards).toHaveCount(4);
  await expect(widget).toHaveClass(/deck-has-desks/);
  await expect(widget.locator('.deck-desks-nav')).toHaveCSS('flex-direction', 'row');
  // two screens: each has its caption, in the order the agent sends them
  await expect(widget.locator('.deck-desk-output')).toHaveText(['DP-1', 'HDMI-A-1']);
  // the number (or the workspace's name) and its apps; an empty workspace shows a dash
  await expect(cards.locator('.deck-desk-num')).toHaveText(['1', 'notes', '1', '2']);
  await expect(cards.nth(2).locator('.deck-desk-apps')).toHaveText('zen · Nautilus');
  await expect(cards.nth(3).locator('.deck-desk-apps')).toHaveText('—');
  await expect(cards.nth(2)).toHaveAttribute('aria-label', '1: zen · Nautilus');
  await expect(cards.nth(2)).toHaveAttribute('aria-pressed', 'true');
  await expect(cards.nth(0)).toHaveClass(/is-active/); // shown on the other screen
  await expect(cards.nth(1)).toHaveClass(/is-urgent/);

  await cards.nth(3).click();
  await expect.poll(() => page.evaluate(() => window.deskCommands)).toEqual([{ id: '4' }]);
  await expect(cards.nth(3)).toHaveAttribute('aria-pressed', 'true');
  await expect(cards.nth(2)).toHaveAttribute('aria-pressed', 'false');
  await expect(cards.nth(2)).not.toHaveClass(/is-active/); // the screen now shows workspace 2
  await expect(cards.nth(0)).toHaveClass(/is-active/);     // the other screen is untouched
});

test('the keys still step through the workspaces', async ({ page }) => {
  const widget = await show(page, true);
  await expect(widget.locator('.deck-desk')).toHaveCount(4);
  await widget.locator('.deck-desks-nav .deck-button').last().click();
  await expect.poll(() => page.evaluate(() => window.deskCommands)).toEqual([{ value: '1' }]);
});

test('the cards fit a small widget without spilling out of it', async ({ page }) => {
  const widget = await show(page, true, { w: 3, h: 3 });
  await expect(widget.locator('.deck-desk')).toHaveCount(4);
  const box = await widget.boundingBox();
  const nav = await widget.locator('.deck-desks-nav').boundingBox();
  expect(nav.y + nav.height).toBeLessThanOrEqual(box.y + box.height + 1); // the keys stay inside; the list scrolls
});

// "previews": each workspace's latest picture, under "Show this computer's screen" (and its Wi-Fi switch)
test('with previews each card shows its workspace picture, and a new one after a switch', async ({ page }) => {
  const widget = await show(page, true, { w: 12, h: 6 }, { options: { previews: true }, cameras: { desktop: true } });
  const shots = widget.locator('img.deck-desk-shot');
  await expect(shots).toHaveCount(4);
  await expect(widget.locator('.deck-desks')).toHaveClass(/deck-desks-shots/);
  for (const i of [0, 1, 2]) await expect(shots.nth(i)).toHaveAttribute('src', /^blob:/);
  await expect(shots.nth(3)).not.toHaveAttribute('src', /.+/); // not shown since the agent started: no picture yet
  await expect(shots.nth(0)).toHaveAttribute('alt', '');
  await expect(widget.locator('.deck-desks-note')).toBeHidden();
  // the cards still say which workspace they are
  await expect(widget.locator('.deck-desk').nth(2)).toHaveAttribute('aria-label', '1: zen · Nautilus');
  const loaded = await shots.nth(0).evaluate(img => img.complete && img.naturalWidth > 0);
  expect(loaded).toBe(true);

  await widget.locator('.deck-desk').nth(3).click();
  await expect(shots.nth(3)).toHaveAttribute('src', /^blob:/);
});

test('with the screen switch off the widget says where to turn it on, and shows no picture', async ({ page }) => {
  const widget = await show(page, true, { w: 12, h: 6 }, { options: { previews: true }, cameras: { desktop: false } });
  await expect(widget.locator('.deck-desk')).toHaveCount(4);
  await expect(widget.locator('img.deck-desk-shot')).toHaveCount(0);
  const note = widget.locator('.deck-desks-note');
  await expect(note).toBeVisible();
  await expect(note).toHaveText('Turn on “Show this computer’s screen” in Settings › General › Cameras'); // the Camera widget's words
});

test('over Wi-Fi the pictures need their own switch', async ({ page }) => {
  const widget = await show(page, true, { w: 12, h: 6 }, { options: { previews: true }, cameras: { desktop: true }, transport: 'wifi' });
  await expect(widget.locator('img.deck-desk-shot')).toHaveCount(4);
  const note = widget.locator('.deck-desks-note');
  await expect(note).toBeVisible();
  await expect(note).toContainText('Wi-Fi');
  for (const i of [0, 1, 2, 3]) await expect(widget.locator('img.deck-desk-shot').nth(i)).not.toHaveAttribute('src', /.+/);
});

test('without the option no picture is asked for', async ({ page }) => {
  const widget = await show(page, true, { w: 12, h: 6 }, { cameras: { desktop: true } });
  await expect(widget.locator('.deck-desk')).toHaveCount(4);
  await page.evaluate(() => { window.previewAsks = 0; const f = window.fetch; window.fetch = (u, i) => { if (String(u).includes('desktop-preview')) window.previewAsks++; return f(u, i); }; });
  await page.waitForTimeout(2500);
  expect(await page.evaluate(() => window.previewAsks)).toBe(0);
  await expect(widget.locator('img.deck-desk-shot')).toHaveCount(0);
});
