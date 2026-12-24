import { API, LOCALE, PANEL_HEADERS, api, fmtHM, h, haptic, icon, t, toast } from '../main.js';
import { W } from '../registry.js';
import { every } from './helpers.js';

// ---------------------------------------------------------------- Mail: unread counts of IMAP accounts
// The agent counts the unread messages of each account set in Settings › General › Mail (every two minutes by default,
// only while a widget or a rule uses the account), so the widget reads /api/mail: each account's name, state, total and
// per-folder counts. Never the server, the user name or the password. A widget that lists messages (an option, off by
// default) says which widget it is, and gets the newest ones' senders and subjects too. Opening one and marking one as
// read are options as well: the phone sends the message's id, and the agent checks the widget that asks.

const ERRORS = { auth: 'w.mail.err.auth', tls: 'w.mail.err.tls', dns: 'w.mail.err.network', refused: 'w.mail.err.network',
  timeout: 'w.mail.err.network', folder: 'w.mail.err.folder' };

/** The account names a widget lists (its "accounts" option), lower case; empty = every account. */
export function listedAccounts(text) {
  return String(text ?? '').split(',').map((s) => s.trim().toLowerCase()).filter(Boolean);
}

/** The accounts a widget shows, in the settings' order. */
export function shownAccounts(accounts, listed) {
  const all = Array.isArray(accounts) ? accounts : [];
  return listed.length ? all.filter((a) => listed.includes(String(a.name ?? '').toLowerCase())) : all;
}

const num = (n) => Number(n || 0).toLocaleString(LOCALE);

function row(a, o) {
  const ok = a.state === 'ok', failed = a.state === 'error';
  // ok with an error kind: some folders were counted and another could not be read; the count is of those read
  const partial = ok && !!a.errorKind;
  const warning = t(ERRORS[a.errorKind] || 'w.mail.err.other');
  const detail = failed ? warning : ok ? (partial ? `${num(a.unread)} · ${warning}` : num(a.unread)) : t(a.state === 'off' ? 'w.mail.notUsed' : 'w.loading');
  const head = h('div', 'ml-row' + (failed || partial ? ' ml-err' : ok && a.unread > 0 ? ' ml-new' : ''),
    h('span', 'ml-name', a.name), h('span', 'ml-count', detail));
  // a folder's own count only with the folders option on, and when there is more than one to tell apart or one of
  // them could not be read
  const folders = Array.isArray(a.folders) ? a.folders : [];
  if (o.folders === false || !folders.length || (folders.length === 1 && !failed && !partial)) return head;
  return h('div', 'ml-acct', head, ...folders.map((f) => h('div', 'ml-row ml-folder' + (f.unread > 0 ? ' ml-new' : ''),
    h('span', 'ml-name', f.name), h('span', 'ml-count', num(f.unread)))));
}

// ---------------------------------------------------------------- the messages of a widget that lists them

const UNDO_MS = 3000;
// message id → { state: 'wait' (a second tap undoes it), 'sent' or 'done', at: when it was done }. Two widgets can list the
// same message.
const marks = new Map();
let openAfter = 0; // a second tap while the browser is starting would open the message twice

/** Asks the agent to do something with a message. Returns whether it did, and says so on the phone when it did not. */
async function ask(what, id, widget, failed, timeout) {
  const ctl = new AbortController();
  const timer = setTimeout(() => ctl.abort(), timeout);
  try {
    const r = await fetch(`${API}/mail/${what}?id=${encodeURIComponent(id)}&widget=${encodeURIComponent(widget)}`,
      { method: 'POST', cache: 'no-store', headers: PANEL_HEADERS, signal: ctl.signal });
    if (!r.ok) toast(t(failed), 'err');
    return r.ok;
  } catch (_) { toast(t('panel.pcNoAnswer'), 'err'); return false; }
  finally { clearTimeout(timer); }
}

async function openMessage(m, widget) {
  if (Date.now() < openAfter) return;
  openAfter = Date.now() + 8000;
  const ok = await ask('open', m.id, widget, 'w.feeds.openFailed', 8000);
  openAfter = ok ? Date.now() + 2000 : 0;
  if (ok) toast(t('w.feeds.opening'), 'ok');
}

/** The first tap marks a message as read after a moment, in which a second one takes it back. */
function markRead(m, widget, redraw, reload) {
  const mark = marks.get(m.id);
  if (mark?.state === 'wait') { clearTimeout(mark.timer); marks.delete(m.id); }
  else if (!mark || mark.state === 'done') { // done and yet listed: it is unread again
    const next = { state: 'wait' };
    next.timer = setTimeout(async () => {
      next.state = 'sent';
      redraw();
      // the agent signs in to the mail server for it, after a count that may be running
      if (await ask('read', m.id, widget, 'w.mail.readFailed', 25_000)) Object.assign(next, { state: 'done', at: performance.now() }); else marks.delete(m.id);
      reload();
    }, UNDO_MS);
    marks.set(m.id, next);
  }
  redraw();
}

/** When a message arrived: the time today, else the date. */
function arrived(ms) {
  const d = new Date(ms), now = new Date();
  if (d.toDateString() === now.toDateString()) return fmtHM(d);
  return d.toLocaleDateString(LOCALE, { day: 'numeric', month: 'short', ...(d.getFullYear() === now.getFullYear() ? {} : { year: 'numeric' }) });
}

function messageRow(m, mark, o, several, widget, redraw, reload) {
  const opens = o.open === true && m.web;
  // a sender's text runs in its own direction, whatever the panel's is
  const own = (cls, text) => { const e = h('span', cls, text); e.dir = 'auto'; return e; };
  const main = h(opens ? 'button' : 'div', 'ml-msg-main', own('ml-from', m.from || '—'),
    own('ml-subject', m.subject || t('w.mail.noSubject')), h('span', 'ml-when', (several ? m.account + ' · ' : '') + arrived(m.at)));
  if (opens) { main.type = 'button'; main.addEventListener('click', () => { haptic(); openMessage(m, widget); }); }
  const row = h('div', 'ml-msg' + (mark ? ' ml-marked' : ''), main);
  if (o.markRead === true) {
    const b = h('button', 'ml-read', icon(mark === 'wait' ? 'rotate-ccw' : 'check'));
    b.type = 'button';
    b.disabled = mark === 'sent';
    b.setAttribute('aria-label', t(mark === 'wait' ? 'w.mail.undo' : 'w.mail.markRead', { subject: m.subject || t('w.mail.noSubject') }));
    b.addEventListener('click', () => { haptic(); markRead(m, widget, redraw, reload); });
    row.append(b);
  }
  return row;
}

W.mail = {
  needs: ['tick'],
  create(box, { o, w, page }) {
    const listed = listedAccounts(o.accounts);
    const widget = `${page?.id}/${w?.id}`;
    const list = h('div', 'ml-list');
    let data = null, failed = false, lastKey = '';
    let asked = 0; // when the answer shown was asked for
    const title = h('div', 'w-title', t('w.mail.title'), h('span', 'w-sub', ''));
    const body = h('div', 'ml-body');
    box.append(title, body);
    const load = () => {
      const now = performance.now();
      return api('/mail' + (o.messages === true ? '?widget=' + encodeURIComponent(widget) : ''), 'GET', 8000)
        .then((r) => { data = r; asked = now; failed = false; }, () => { failed = true; return false; });
    };
    // One marked as read is left out of an answer from before that. A later answer that has it means it is unread again:
    // it was marked so on the computer, and it is a message like any other.
    const markOf = (m) => { const mark = marks.get(m.id); return mark?.state === 'done' && asked >= mark.at ? undefined : mark?.state; };
    const reload = () => load().then(render);
    const render = () => {
      // null from an agent that does not list messages for this widget: the counts alone
      const messages = o.messages === true && Array.isArray(data?.messages) ? data.messages.filter((m) => markOf(m) !== 'done') : null;
      const key = JSON.stringify([data, failed, messages?.map(markOf), messages && new Date().toDateString()]);
      if (key === lastKey) return;
      lastKey = key;
      const sub = title.querySelector('.w-sub');
      const empty = (text) => { sub.textContent = ''; box.classList.remove('ml-has-new'); body.replaceChildren(h('div', 'empty', text)); };
      // a failed refresh never leaves the last counts up as if they were current
      if (failed || !data) { empty(t(failed ? 'w.unavailable' : 'w.loading')); return; }
      if (!data.enabled) { empty(t('w.mail.turnOn')); return; }
      const shown = shownAccounts(data.accounts, listed);
      if (!shown.length) { empty(t(data.accounts?.length ? 'w.mail.noMatch' : 'w.mail.none')); return; }
      // one marked as read is out of the count as well, before the agent is asked again
      const gone = messages ? data.messages.length - messages.length : 0;
      const total = Math.max(0, shown.filter((a) => a.state === 'ok').reduce((n, a) => n + (a.unread || 0), 0) - gone);
      const at = Math.max(0, ...shown.map((a) => a.checked || 0));
      sub.textContent = total ? t('w.mail.unread', { n: num(total) }) : at ? fmtHM(new Date(at)) : '';
      box.classList.toggle('ml-has-new', total > 0);
      // with messages, an account's line only where it says more than the total in the title does
      const lines = !messages ? shown
        : shown.filter((a) => shown.length > 1 || a.state !== 'ok' || a.errorKind || (o.folders !== false && a.folders?.length > 1));
      if (messages && !messages.length && !lines.length) { body.replaceChildren(h('div', 'empty', t(total ? 'w.loading' : 'w.mail.nothing'))); return; }
      list.classList.toggle('ml-with', !!messages?.length);
      const top = list.scrollTop;
      list.replaceChildren(...lines.map((a) => row(a, o)), ...(messages || []).map((m) => messageRow(m, markOf(m), o, shown.length > 1, widget, render, reload)));
      if (list.parentNode !== body) body.replaceChildren(list);
      list.scrollTop = top; // a new count does not take the list back to its start
    };
    const tick = every(30_000, async () => { const ok = await load(); render(); return ok; }, 10_000);
    return { update: () => { tick(); render(); } };
  },
};
