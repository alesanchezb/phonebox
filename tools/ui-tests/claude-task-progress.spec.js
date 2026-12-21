const { test, expect } = require('@playwright/test');

// A Claude Code chat's own task list (Settings › Claude Code › task progress): the row carries the count and the
// running step, whatever WorkBuddy's own row setting says, and the details carry every task with its state.
async function show(page, { progress, detail = 'full' }) {
  await page.goto('/panel/');
  await page.evaluate(() => {
    localStorage.clear();
    localStorage.setItem('pb-demo-config', JSON.stringify({
      night: { enabled: false }, rules: [], shortcuts: [], display: { language: 'en' },
      pages: [{ id: 'one', title: 'One', widgets: [{ id: 's', type: 'sessions', x: 0, y: 0, w: 8, h: 6, options: {} }] }],
    }));
  });
  await page.reload();
  await page.evaluate(async ({ progress, detail }) => {
    const { D, emit, agentClock } = await import('/panel/main.js');
    window.onAppPause(true);
    const now = agentClock();
    D.work = {
      sessions: [{ id: 'claude:abc', tool: 'claude', name: 'phonebox', project: 'phonebox', status: 'busy', waitingFor: null,
        since: now - 60_000, startedAt: now - 120_000, outcome: null, pid: 100 }],
      github: { user: null, notifications: 0, reviewRequests: [], myPrs: [], error: null },
      workbuddy: { installed: false, approvals: false, sessions: false, progressDetail: detail },
      progress,
    };
    emit('work');
  }, { progress, detail });
}

const steps = [
  { subject: 'Read the reader', status: 'completed' },
  { subject: 'Wire the feed', status: 'in_progress' },
  { subject: 'Draw the row', status: 'pending' },
];

test('a Claude Code row shows its task count and the running task, and no step list on the row', async ({ page }) => {
  await show(page, { progress: { 'claude:abc': { done: 1, total: 3, current: 'Wire the feed', steps } } });
  const row = page.locator('button.sess');
  await expect(row.locator('.sess-meta')).toContainText('1/3 steps · Wire the feed');
  // WorkBuddy's "full" row setting is WorkBuddy's: a Claude row keeps its list to the details
  await expect(row.locator('.sess-steps')).toHaveCount(0);
});

test('the details list every task with its state, and a dash for a name that was not shared', async ({ page }) => {
  await show(page, { progress: { 'claude:abc': { done: 1, total: 3, current: null, steps: steps.map((s) => ({ subject: null, status: s.status })) } } });
  const row = page.locator('button.sess');
  await expect(row.locator('.sess-meta')).toContainText('1/3 steps');
  await expect(row.locator('.sess-meta')).not.toContainText('Wire the feed');
  await row.click();
  const list = page.locator('.session-steps');
  await expect(list.locator('.step-row')).toHaveCount(3);
  await expect(list.locator('.step-row.step-completed .step-mark')).toHaveText('✓');
  await expect(list.locator('.step-row.step-in_progress .step-subject')).toHaveText('—');
});

test('a Claude Code row without an entry draws no count', async ({ page }) => {
  await show(page, { progress: {} });
  await expect(page.locator('button.sess .sess-meta')).not.toContainText('steps');
});
