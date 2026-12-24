// The month's Calendar with "Show events" on: a dot for each event, a tap on a day lists what is on it, and where the list
// goes by the widget's shape. The demo makes up the events: a meeting each Monday, sport each Thursday, a birthday and a
// dentist's appointment on the 20th.
const { test, expect } = require('@playwright/test');

const NOW = '2026-12-16T10:00:00'; // a Wednesday
const calendar = (options, size = { w: 4, h: 4 }) => ({ id: 'c', type: 'calendar', x: 0, y: 0, ...size, options });

async function open(page, widget, { now = NOW, display = {} } = {}) {
  await page.clock.install({ time: new Date(now) });
  await page.goto('/panel/');
  await page.evaluate((c) => { localStorage.clear(); localStorage.setItem('pb-demo-config', JSON.stringify(c)); }, {
    night: { enabled: false }, rules: [], shortcuts: [], display: { language: 'en', ...display }, pages: [{ id: 'one', title: 'One', widgets: [widget] }],
  });
  await page.reload();
  await expect(page.locator('.w-calendar')).toBeVisible();
}
/** Answers /calendar/month in the page with what answer(url) returns, and records the requests in window.__asked. */
const answer = (page, body) => page.evaluate((text) => {
  const real = window.fetch;
  window.__asked = [];
  window.fetch = async (url, init) => {
    if (!String(url).includes('/calendar/month')) return real(url, init);
    window.__asked.push(String(url));
    const made = new Function('q', `return (${text})(q)`)(new URL(String(url), location.href).searchParams);
    if (made === null) throw new TypeError('offline');
    return new Response(JSON.stringify(made), { headers: { 'Content-Type': 'application/json' } });
  };
}, body.toString());

const day = (page, n) => page.locator('.cal-d.ev:not(.out)').filter({ has: page.getByText(String(n), { exact: true }) });
const listed = (page) => page.locator('.cal-list .ag-title');

test('a day has a dot in each calendar\'s colour, and a tap folds the month into its week above the list', async ({ page }) => {
  await open(page, calendar({ events: true }));
  await expect(day(page, 20).locator('.cal-dots i')).toHaveCount(2);
  await expect(day(page, 18).locator('.cal-dots i')).toHaveCount(0);
  await expect(day(page, 20)).toHaveAttribute('aria-label', 'Sunday 20 December (2)');
  await expect(page.locator('.cal-list')).toBeHidden();

  await day(page, 20).click();
  await expect(page.locator('.cal-d:visible')).toHaveText(['14', '15', '16', '17', '18', '19', '20']);
  await expect(page.locator('.cal-list .ag-day').first()).toHaveText(/^Sun,? 20 Dec$/);
  await expect(listed(page).first()).toHaveText("Mum's birthday");
  await expect(listed(page).nth(1)).toHaveText('Dentist');
  await expect(page.locator('.cal-list .ag-time').first()).toHaveText('all day');

  await day(page, 18).click(); // a day with nothing on says so, and the list goes on with the next ones
  await expect(page.locator('.cal-list > *').nth(1)).toHaveText('No events');
  await expect(listed(page).first()).toHaveText("Mum's birthday");
  await day(page, 18).click(); // again: the whole month
  await expect(page.locator('.cal-d:visible')).toHaveCount(35);
  await expect(page.locator('.cal-list')).toBeHidden();
});

test('a wide widget has the list next to the month and a tall one below it, from today on', async ({ page }) => {
  for (const [size, beside] of [[{ w: 10, h: 5 }, true], [{ w: 3, h: 6 }, false]]) {
    await open(page, calendar({ events: true }, size));
    const list = page.locator('.cal-list');
    await expect(list).toBeVisible();
    await expect(list.locator('.ag-day').first()).toHaveText('today', { ignoreCase: true });
    await expect(listed(page).first()).toHaveText('Gym'); // tomorrow: today has nothing left
    const grid = await page.locator('.cal').boundingBox(), box = await list.boundingBox();
    expect(beside ? box.x >= grid.x + grid.width : box.y >= grid.y + grid.height).toBe(true);
    await day(page, 20).click();
    await expect(page.locator('.cal-d:visible')).toHaveCount(35); // the month stays
    await expect(listed(page).first()).toHaveText("Mum's birthday");
  }
});

test('a minute without a touch comes back to today, also while the list is drawn again', async ({ page }) => {
  await open(page, calendar({ events: true }));
  await page.locator('.cal-nav').last().click();
  await day(page, 20).click();
  await expect(page.locator('.cal-month')).toHaveText('January 2027');
  await page.clock.runFor(50_000);
  await page.locator('.cal-list').dispatchEvent('pointerdown'); // a touch on the list keeps it for another minute
  await page.clock.runFor(50_000);
  await expect(page.locator('.cal-month')).toHaveText('January 2027');
  await page.clock.runFor(15_000);
  await expect(page.locator('.cal-month')).toHaveText('December 2026');
  await expect(page.locator('.cal-list')).toBeHidden();
});

test('only the calendars it lists count', async ({ page }) => {
  await open(page, calendar({ events: true, calendars: 'family, Personal' }));
  await expect(day(page, 20).locator('.cal-dots i')).toHaveCount(2);
  await expect(day(page, 17).locator('.cal-dots i')).toHaveCount(1);
  await expect(day(page, 14).locator('.cal-dots i')).toHaveCount(0); // Work
});

test('without the option it is the plain month, and asks for nothing', async ({ page }) => {
  await open(page, calendar({}));
  await answer(page, () => ({ state: 'ok', events: [], errors: [] }));
  await expect(page.locator('span.cal-d')).toHaveCount(35);
  await expect(page.locator('.cal-dots, .cal-list, button.cal-d')).toHaveCount(0);
  await page.clock.runFor(130_000);
  expect(await page.evaluate(() => window.__asked)).toEqual([]);
});

test('it asks for the weeks on screen every two minutes, and at once for another month', async ({ page }) => {
  await open(page, calendar({ events: true }));
  await answer(page, () => ({ state: 'ok', events: [], errors: ['Work: no answer in 20 s'] }));
  await page.clock.runFor(121_000);
  await expect.poll(() => page.evaluate(() => window.__asked.length)).toBe(1);
  await expect(page.locator('.w-calendar .ag-err')).toBeVisible(); // a calendar the agent could not read
  await page.locator('.cal-nav').last().click();
  await expect.poll(() => page.evaluate(() => window.__asked.length)).toBe(2);
  const [from, to] = await page.evaluate(() => { const q = new URL(window.__asked[1], location.href).searchParams; return [Number(q.get('from')), Number(q.get('to'))].map((ms) => new Date(ms).toString().slice(0, 21)); });
  expect([from, to]).toEqual(['Mon Dec 28 2026 00:00', 'Mon Feb 22 2027 00:00']);
});

test('it says why a month has no events: still being read, too far away, or no answer', async ({ page }) => {
  await open(page, calendar({ events: true }, { w: 10, h: 5 }));
  await answer(page, () => (window.__state === null ? null : { state: window.__state || 'reading', events: [], errors: [] }));
  const next = page.locator('.cal-nav').last(), said = page.locator('.cal-list .cal-none');
  await next.click();
  await expect(said).toHaveText('Loading…');
  await page.evaluate(() => { window.__state = 'ok'; });
  await page.clock.runFor(6_000); // asked again soon, not two minutes later
  await expect(said).toHaveText('No events');
  await page.evaluate(() => { window.__state = 'outside'; });
  await next.click();
  await expect(said).toHaveText('Events this far from today are not read');
  await page.evaluate(() => { window.__state = null; });
  await next.click();
  await expect(said).toHaveText(/unavailable/i);
});

test('a read that fails keeps the events that were there', async ({ page }) => {
  await open(page, calendar({ events: true }));
  await expect(day(page, 20).locator('.cal-dots i')).toHaveCount(2);
  await answer(page, () => null);
  await page.clock.runFor(125_000);
  await expect.poll(() => page.evaluate(() => window.__asked.length)).toBeGreaterThan(0);
  await expect(day(page, 20).locator('.cal-dots i')).toHaveCount(2);
});

test.describe('the days an event is on', () => {
  // clocks change at midnight here: Sunday 6 September 2026 starts at 01:00
  test.use({ timezoneId: 'America/Santiago' });
  test('each day it touches, whatever the clocks do; one that ends at midnight is not on the next', async ({ page }) => {
    await page.goto('/panel/');
    const days = await page.evaluate(async () => {
      const { eventsByDay, dotColors, midnight } = await import('/panel/widgets/events.js');
      const { calendarEvents } = await import('/panel/main.js');
      const at = (...d) => new Date(2026, 8, ...d).getTime();
      const events = calendarEvents([
        { title: 'trip', start: Date.UTC(2026, 8, 4), end: Date.UTC(2026, 8, 8), allDay: true, color: 'a' }, // 4 to 7
        { title: 'night', start: at(5, 22), end: at(6, 3), color: 'b' },
        { title: 'evening', start: at(6, 20), end: at(7), color: 'b' },
        { title: 'instant', start: at(8, 9), end: at(8, 9), color: 'c' },
        { title: 'before', start: at(1, 9), end: at(1, 10), color: 'c' },
      ]);
      const map = eventsByDay(events, midnight(at(3)), midnight(at(12)));
      return {
        days: [...map].sort((a, b) => a[0] - b[0]).map(([ms, list]) => [new Date(ms).toString().slice(4, 15), list.map((e) => e.title)]),
        dots: [dotColors([]), dotColors([{ color: 'a' }, { color: 'a' }, { color: 'a' }, { color: 'b' }, { color: 'c' }]), dotColors([{ color: 'a' }, { color: 'a' }])],
      };
    });
    expect(days.days).toEqual([
      ['Sep 04 2026', ['trip']], ['Sep 05 2026', ['trip', 'night']], ['Sep 06 2026', ['trip', 'night', 'evening']], ['Sep 07 2026', ['trip']], ['Sep 08 2026', ['instant']],
    ]);
    expect(days.dots).toEqual([[], ['a', 'b', 'c'], ['a', 'a']]);
  });
});
