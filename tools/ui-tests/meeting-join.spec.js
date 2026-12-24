// Joining an event's online meeting from Agenda and Next up: when the button is there, what a tap asks the agent for, and
// that it leaves the event's title readable.
const { test, expect } = require('@playwright/test');

const NOW = new Date('2026-12-16T10:00:00');
const widget = (type, options, size = { w: 6, h: 5 }) => ({ id: 'w', type, x: 0, y: 0, ...size, options });

/** A panel with one widget and these events: [title, minutes until the start, minutes it takes, more]. */
async function open(page, w, events) {
  await page.clock.setFixedTime(NOW);
  await page.goto('/panel/');
  await page.evaluate((c) => { localStorage.clear(); localStorage.setItem('pb-demo-config', JSON.stringify(c)); }, {
    night: { enabled: false }, rules: [], shortcuts: [], display: { language: 'en' }, pages: [{ id: 'one', title: 'One', widgets: [w] }],
  });
  await page.reload();
  await expect(page.locator('.w-agenda, .w-nextup')).toBeVisible();
  await page.evaluate(async (list) => {
    const { D, emit } = await import('/panel/main.js');
    const real = window.fetch;
    window.__joined = [];
    window.fetch = (url, init) => {
      if (String(url).includes('/calendar/join')) { window.__joined.push({ query: new URL(String(url), location.href).search, method: init?.method }); if (window.__refuse) return Promise.resolve(new Response('{"error":"no"}', { status: 400 })); }
      return String(url).endsWith('/api/calendar') ? new Promise(() => {}) : real(url, init);
    };
    D.calendar = { updated: Date.now(), errors: [], events: list.map(([title, inMin, mins, more]) => ({
      title, start: Date.now() + inMin * 60_000, end: Date.now() + (inMin + mins) * 60_000, calendar: 'Work', color: '#60a5fa', ...more })) };
    emit('calendar');
  }, events);
}
const zoom = (id) => ({ id, join: 'Zoom' });
const buttons = (page) => page.locator('.join-btn');

test('an agenda offers it from a quarter of an hour before a meeting until its end, for events that have one', async ({ page }) => {
  await open(page, widget('agenda', { join: true }), [
    ['Running', -30, 60, zoom('a1')], ['Soon', 15, 30, zoom('b2')], ['No meeting', 5, 30], ['Later', 16, 30, zoom('c3')], ['Whole day', -600, 1440, { ...zoom('d4'), allDay: true }],
  ]);
  await expect(page.locator('.ag-row')).toHaveCount(5);
  await expect(page.locator('.ag-row:has(.join-btn) .ag-title')).toHaveText(['Running', 'Soon']);
  await expect(buttons(page).first()).toHaveAccessibleName('Join Running');
});

test('a tap asks the agent for that event by its id and names the widget; a second one is not sent', async ({ page }) => {
  await open(page, widget('agenda', { join: true }), [['Standup', 5, 15, zoom('AB/1&')]]);
  await buttons(page).click();
  await buttons(page).click();
  await expect(page.locator('#toast')).toContainText('Opening the meeting on the PC');
  expect(await page.evaluate(() => window.__joined)).toEqual([{ query: '?id=AB%2F1%26&widget=one%2Fw', method: 'POST' }]);
});

test('a refusal is said, and can be tried again', async ({ page }) => {
  await open(page, widget('nextup', { join: true }), [['Standup', 5, 15, zoom('a1')]]);
  await page.evaluate(() => { window.__refuse = true; });
  await buttons(page).click();
  await expect(page.locator('#toast')).toContainText('Could not open the meeting');
  await buttons(page).click();
  await expect.poll(() => page.evaluate(() => window.__joined.length)).toBe(2);
});

test('without the option there is no button, whatever the events carry', async ({ page }) => {
  for (const type of ['agenda', 'nextup']) {
    await open(page, widget(type, {}), [['Standup', 5, 15, zoom('a1')]]);
    await expect(page.locator('.w-agenda, .w-nextup')).toContainText('Standup');
    await expect(buttons(page)).toHaveCount(0);
  }
});

test('Next up offers the meeting of its event, or by name the one that starts while that is running', async ({ page }) => {
  await open(page, widget('nextup', { join: true }), [['Focus time', -60, 180], ['Standup', 10, 15, zoom('a1')]]);
  await expect(page.locator('.nu-title')).toHaveText('Focus time');
  await expect(buttons(page)).toHaveText('Join Standup');
  await open(page, widget('nextup', { join: true }), [['Review', -10, 30, zoom('b2')], ['Standup', 10, 15, zoom('a1')]]);
  await expect(buttons(page)).toHaveText('Join');
  await buttons(page).click();
  await expect.poll(() => page.evaluate(() => window.__joined[0]?.query)).toBe('?id=b2&widget=one%2Fw');
});

test('an agenda with room for one event shows the meeting that starts now, next to its button', async ({ page }) => {
  await open(page, widget('agenda', { join: true }, { w: 5, h: 1 }), [['Focus time', -60, 180], ['Standup with the whole team and guests', 5, 15, zoom('a1')]]);
  const title = page.locator('.ag-big-t');
  await expect(title).toHaveText('Standup with the whole team and guests');
  const text = await title.boundingBox(), button = await buttons(page).boundingBox(), box = await page.locator('.w-agenda').boundingBox();
  expect(text.x + text.width).toBeLessThanOrEqual(button.x);
  expect(button.y).toBeGreaterThanOrEqual(box.y);
  expect(button.y + button.height).toBeLessThanOrEqual(box.y + box.height);
  // the meeting is over: the plain layout again
  await page.evaluate(async () => { const { D, emit } = await import('/panel/main.js'); D.calendar.events.pop(); emit('calendar'); });
  await expect(title).toHaveText('Focus time');
  await expect(page.locator('.w-agenda')).not.toHaveClass(/\bjoin\b/);
});

test('in a narrow agenda the title keeps its room', async ({ page }) => {
  await open(page, widget('agenda', { join: true }, { w: 4, h: 4 }), [['Design review', -20, 45, zoom('a1')]]);
  const shown = await page.locator('.ag-title').evaluate((e) => e.scrollWidth <= e.clientWidth + 1);
  expect(shown).toBe(true);
  await expect(buttons(page)).toHaveAccessibleName('Join Design review');
});
