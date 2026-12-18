// Virtual desktops: the previous / next keys everywhere, and on niri (__demoNiri: Niri.Desktops through the Control
// Deck state) a card per workspace, grouped by screen, that focuses the workspace by its id.
const { test, expect } = require('@playwright/test');

async function show(page, niri, size = { w: 6, h: 6 }) {
  await page.addInitScript(niri => { window.__demoOs = 'linux'; window.__demoNiri = niri; }, niri);
  await page.goto('/panel/style.css');
  await page.evaluate(size => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({ night: { enabled: false }, shortcuts: [],
      pages: [{ id: 'desks', title: 'Desks', widgets: [{ id: 'desks', type: 'desktops', x: 0, y: 0, ...size, options: {} }] }] }));
  }, size);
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
