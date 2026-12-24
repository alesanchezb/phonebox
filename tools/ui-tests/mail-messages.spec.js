// The messages of the Mail widget: when the phone asks for them, what a row says and does, marking one as read and taking
// that back, and the settings that go with them (an account's filters, the "new mail arrives" rule).
const { test, expect } = require('@playwright/test');

const ONE = [{ name: 'Work', host: 'imap.gmail.com', username: 'me@example.test' }];
const TWO = [{ name: 'Work', host: 'imap.gmail.com', username: 'me@example.test', folders: 'INBOX, Clients' }, { name: 'Home', host: 'imap.example.net', username: 'home@example.test' }];
const ALL = { messages: true, open: true, markRead: true };

/** A panel with Mail widgets: [id, options, size]. Every call about mail is written down; window.__refuse answers with an error. */
async function open(page, widgets, accounts = ONE, display = { language: 'en' }) {
  await page.addInitScript(() => {
    window.__mail = [];
    let demo = window.fetch;
    // the demo puts its own fetch in place: this one stays in front of it
    Object.defineProperty(window, 'fetch', { configurable: true, set(f) { demo = f; }, get: () => (url, init) => {
      const u = new URL(String(url?.url ?? url), location.href);
      if (/\/api\/mail(\/|$)/.test(u.pathname)) {
        window.__mail.push([init?.method || 'GET', u.pathname.split('/api')[1], Object.fromEntries(u.searchParams)]);
        if (window.__refuse && init?.method === 'POST') return Promise.resolve(new Response('{"error":"no"}', { status: 400 }));
        if (window.__again && init?.method === 'POST') return Promise.resolve(new Response('{"ok":true}', { status: 200 })); // and the message stays unread
      }
      return demo.call(window, url, init);
    } });
  });
  await page.goto('/panel/');
  await page.evaluate((c) => { localStorage.clear(); localStorage.setItem('pb-demo-config', JSON.stringify(c)); }, {
    night: { enabled: false }, rules: [], shortcuts: [], display, mail: { enabled: true, accounts },
    pages: [{ id: 'one', title: 'One', widgets: widgets.map(([id, options, size]) => ({ id, type: 'mail', x: 0, y: 0, w: 5, h: 4, ...size, options })) }],
  });
  await page.reload();
  await expect(page.locator('.w-mail .ml-list, .w-mail .empty').first()).toBeVisible();
}
const calls = (page, path) => page.evaluate((p) => window.__mail.filter((c) => c[1] === p), path);
const rows = (page) => page.locator('.ml-msg');

test('without the option nothing is asked for and nothing listed', async ({ page }) => {
  await open(page, [['ml', { open: true, markRead: true }]]);
  await expect(page.locator('.w-mail .ml-count')).toHaveText('3');
  await expect(rows(page)).toHaveCount(0);
  for (const [, , query] of await calls(page, '/mail')) expect(query).toEqual({});
});

test('with it the newest come first, each with its sender, subject and time, and the widget says who asks', async ({ page }) => {
  await open(page, [['ml', { messages: true }]]);
  await expect(page.locator('.ml-from')).toHaveText(['Ana Ruiz', 'GitHub', 'Luis Ortega']);
  await expect(page.locator('.ml-subject')).toHaveText(['Invoice for December', '[phonebox] New comment on the calendar pull request', '(no subject)']);
  await expect(page.locator('.ml-when').first()).not.toBeEmpty();
  await expect(page.locator('.w-mail .w-sub')).toHaveText('3 unread');
  await expect(page.locator('.ml-row')).toHaveCount(0); // one account: the title has its count
  expect((await calls(page, '/mail'))[0][2]).toEqual({ widget: 'one/ml' });
  // and nothing to press: opening and marking are options of their own
  await expect(page.locator('.w-mail button')).toHaveCount(0);
});

test('a tap opens a message by its id, once, and only one that has a page to open', async ({ page }) => {
  await open(page, [['ml', { messages: true, open: true }]]);
  await rows(page).nth(1).getByRole('button').click();
  await rows(page).nth(1).getByRole('button').click();
  await expect(page.locator('#toast')).toContainText('Opening on the PC');
  expect(await calls(page, '/mail/open')).toEqual([['POST', '/mail/open', { id: '0-0-1', widget: 'one/ml' }]]);
  // an account that is not Gmail has no page for a message
  await open(page, [['ml', { messages: true, open: true }]], [{ ...ONE[0], host: 'imap.example.net' }]);
  await expect(rows(page)).toHaveCount(3);
  await expect(page.locator('.w-mail button')).toHaveCount(0);
});

test('the check marks a message as read after a moment, in the list and in the count', async ({ page }) => {
  await open(page, [['ml', ALL], ['two', { messages: true }, { x: 6 }]]);
  await page.getByRole('button', { name: 'Mark as read: Invoice for December' }).click();
  await expect(page.locator('.ml-marked .ml-from')).toHaveText(['Ana Ruiz', 'Ana Ruiz']); // both widgets list it
  expect(await calls(page, '/mail/read')).toEqual([]); // it can still be taken back
  await expect(page.locator('.ml-from')).toHaveText(['GitHub', 'Luis Ortega', 'GitHub', 'Luis Ortega'], { timeout: 6000 });
  await expect(page.locator('.w-mail .w-sub')).toHaveText(['2 unread', '2 unread']);
  expect(await calls(page, '/mail/read')).toEqual([['POST', '/mail/read', { id: '0-0-0', widget: 'one/ml' }]]);
});

test('a second tap takes it back, and nothing is sent', async ({ page }) => {
  await open(page, [['ml', ALL]]);
  await page.getByRole('button', { name: 'Mark as read: Invoice for December' }).click();
  await page.getByRole('button', { name: 'Undo' }).click();
  await expect(page.locator('.ml-marked')).toHaveCount(0);
  await page.waitForTimeout(3400);
  expect(await calls(page, '/mail/read')).toEqual([]);
  await expect(rows(page)).toHaveCount(3);
});

test('one that is unread again after it was marked is a message like any other', async ({ page }) => {
  await open(page, [['ml', ALL]]);
  await page.evaluate(() => { window.__again = true; }); // as when it is marked as unread on the computer
  const mark = page.getByRole('button', { name: 'Mark as read: Invoice for December' });
  for (let n = 1; n <= 2; n++) {
    await mark.click();
    await expect(page.locator('.ml-marked')).toHaveCount(1);
    await expect.poll(() => calls(page, '/mail/read').then((c) => c.length), { timeout: 6000 }).toBe(n);
    await expect(page.locator('.ml-marked')).toHaveCount(0);
    await expect(page.locator('.ml-from')).toHaveText(['Ana Ruiz', 'GitHub', 'Luis Ortega']);
    await expect(page.locator('.w-mail .w-sub')).toHaveText('3 unread');
  }
});

test('one that could not be marked comes back, and the phone says so', async ({ page }) => {
  await open(page, [['ml', ALL]]);
  await page.evaluate(() => { window.__refuse = true; });
  await rows(page).first().locator('.ml-read').click();
  await expect(page.locator('#toast')).toContainText('Could not mark it as read', { timeout: 6000 });
  await expect(page.locator('.ml-marked')).toHaveCount(0);
  await expect(rows(page)).toHaveCount(3);
  await rows(page).first().getByRole('button').first().click();
  await expect(page.locator('#toast')).toContainText('Could not open it on the PC');
});

test('several accounts keep their lines and name each message’s account; one row high is the newest message alone', async ({ page }) => {
  await open(page, [['ml', { ...ALL, folders: false }]], TWO);
  await expect(page.locator('.ml-row .ml-name')).toHaveText(['Work', 'Home']);
  await expect(page.locator('.ml-when').first()).toHaveText(/^Work · /);
  await open(page, [['ml', ALL, { h: 1 }]], TWO);
  await expect(page.locator('.ml-msg:visible')).toHaveCount(1);
  await expect(page.locator('.ml-row:visible, .ml-read:visible')).toHaveCount(0);
  await expect(page.locator('.ml-when').first()).toBeVisible();
  const box = await page.locator('.w-mail').boundingBox(), text = await page.locator('.ml-subject').first().boundingBox();
  expect(text.y + text.height).toBeLessThanOrEqual(box.y + box.height);
});

test('no unread mail is said in words', async ({ page }) => {
  await open(page, [['ml', { ...ALL, accounts: 'Home' }]], TWO);
  await expect(page.locator('.w-mail .empty')).toHaveText('No unread mail');
});

test('a list that was scrolled stays where it is when a new count comes', async ({ page }) => {
  await open(page, [['ml', { ...ALL, accounts: 'Old' }, { h: 3 }]], [...TWO, { ...ONE[0], name: 'Old' }]);
  await expect(rows(page)).toHaveCount(12);
  const list = page.locator('.ml-list');
  await list.evaluate((e) => { e.scrollTop = 120; });
  await rows(page).nth(3).locator('.ml-read').click(); // draws the list again
  await expect(page.locator('.ml-marked')).toHaveCount(1);
  expect(await list.evaluate((e) => e.scrollTop)).toBeGreaterThan(80);
});

test('Settings: which mail of an account counts, with the Primary tab for Gmail alone', async ({ page }) => {
  await page.goto('/settings/');
  await page.waitForFunction(() => typeof cfg === 'object' && cfg && typeof renderMail === 'function');
  await page.evaluate(() => { cfg.mail = { enabled: true, accounts: [{ name: 'Work', host: 'imap.gmail.com', username: 'me@example.test' }, { name: 'Home', host: 'imap.example.net', username: 'u' }] }; renderMail(); });
  const accounts = page.locator('#mailAccounts .mail-account');
  const hidden = (i) => accounts.nth(i).locator('.mail-primary').evaluate((e) => e.hidden);
  expect([await hidden(0), await hidden(1)]).toEqual([false, true]);
  const set = (i, selector, change) => accounts.nth(i).locator(selector).evaluate((e, c) => { Object.assign(e, c); e.dispatchEvent(new Event('input')); e.dispatchEvent(new Event('change')); }, change);
  await set(0, '.mail-primary input', { checked: true });
  await set(0, '.mail-days', { value: '9999' });
  await set(1, '.mail-days', { value: '7' });
  expect(await page.evaluate(() => cfg.mail.accounts.map((a) => [a.days, a.primary]))).toEqual([[365, true], [7, undefined]]);
  // typing another server hides the box; one that is on stays in sight, to be turned off
  await set(1, 'input[aria-label="IMAP server"]', { value: 'imap.gmail.com' });
  await set(0, 'input[aria-label="IMAP server"]', { value: 'imap.example.org' });
  expect([await hidden(0), await hidden(1)]).toEqual([false, false]);
});

test('Settings: the new mail rule counts by default, and says that a sender or a subject goes to the phone', async ({ page }) => {
  await page.goto('/settings/');
  await page.waitForFunction(() => typeof cfg === 'object' && cfg && typeof renderRules === 'function');
  await page.evaluate(() => { cfg.rules = []; renderRules(); });
  await page.locator('#rulePresets button', { hasText: 'New mail → notification' }).evaluate((b) => b.click());
  expect(await page.evaluate(() => cfg.rules.map((r) => [r.when, r.then, r.text]))).toEqual([['mail-new', 'notify', '{detail}']]);
  const card = page.locator('#ruleList .rule');
  await expect(card.locator('.rsentence')).toHaveText('When new mail arrives, show the notification “{detail}”.');
  await expect(card).toContainText("In the text, {from} and {subject} are the new messages' sender and subject; they are sent to the phone.");
  await expect(card.locator('input[placeholder^="any account or sender"]')).toHaveCount(1);
});
