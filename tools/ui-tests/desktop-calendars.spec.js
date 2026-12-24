// Settings › Calendars › Add a calendar of this computer (Linux): the calendars of the desktop's accounts, picked from a
// list instead of typed as an ICS address.
const { test, expect } = require('@playwright/test');

async function openCalendars(page, os, calendars = []) {
  await page.setViewportSize({ width: 1280, height: 900 });
  await page.addInitScript((os) => { window.__demoOs = os; }, os);
  await page.goto('/panel/style.css');
  await page.evaluate((calendars) => {
    localStorage.setItem('pb-demo-config', JSON.stringify({ display: { language: 'en' }, pages: [], calendars }));
  }, calendars);
  await page.goto('/settings/#s/data/calendars');
  await expect(page.locator('.cal-row')).toHaveCount(calendars.length);
}

test('a picked calendar is added with its colour, and one named after an address without a name', async ({ page }) => {
  await openCalendars(page, 'linux');
  await expect(page.locator('#calDesktopHint')).toBeVisible();
  await page.locator('#calAddDesktop').click();
  // the account is not repeated behind a calendar that has the same name
  await expect(page.locator('#calMacPick button')).toHaveText(['me@example.test', 'Family · me@example.test']);
  await page.locator('#calMacPick button', { hasText: 'Family' }).click();
  await page.locator('#calMacPick button').click();
  await expect(page.locator('#calMacPick')).toBeHidden(); // nothing left to add
  // the name goes to the phone: the address stays here, and the row is there to be given one
  expect(await page.evaluate(() => cfg.calendars)).toEqual([
    { name: 'Family', url: 'desktop-calendar:demo-family', color: '#f472b6' },
    { name: '', url: 'desktop-calendar:demo-main', color: '#9fe1e7' },
  ]);
  await expect(page.locator('.cal-row .cal-url')).toHaveText(['Calendar of this computer', 'Calendar of this computer']);
  await page.locator('#calAddDesktop').click();
  await expect(page.locator('#toast')).toHaveText('Every calendar of this computer is added already.');
});

for (const [os, own] of [['windows', []], ['macos', ['calAddMac']], ['linux', ['calAddDesktop']]]) {
  test(`${os} offers ${own.length ? 'its own calendars' : 'ICS addresses only'}`, async ({ page }) => {
    await openCalendars(page, os);
    await expect(page.locator('#calAdd')).toBeVisible();
    for (const id of ['calAddMac', 'calAddDesktop']) await expect(page.locator('#' + id)).toBeVisible({ visible: own.includes(id) });
  });
}

test('the reason is shown when the desktop has no calendar service', async ({ page }) => {
  await openCalendars(page, 'linux');
  await page.evaluate(() => {
    const real = window.fetch;
    window.fetch = (url, o) => (String(url).endsWith('/api/calendars/desktop')
      ? Promise.resolve(new Response(JSON.stringify({ state: 'unavailable', why: 'Evolution Data Server is not installed', calendars: [] }), { status: 200 }))
      : real(url, o));
  });
  await page.locator('#calAddDesktop').click();
  await expect(page.locator('#toast')).toHaveText('Evolution Data Server is not installed');
  await expect(page.locator('#calMacPick')).toBeHidden();
  await expect(page.locator('.cal-row')).toHaveCount(0);
});
