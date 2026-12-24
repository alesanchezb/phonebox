import { API, LOCALE, PANEL_HEADERS, api, calendarEvents, fmtHM, h, haptic, icon, t, toast, tp, tpv } from '../main.js';

// What the calendar widgets share: naming a day, joining an event's online meeting (Agenda, Next up) and the events of a
// month (Calendar).

/** The midnight a moment's day starts with, or that of a day later (plus) or earlier. Built from the date, as a day is not always 24 hours. */
export function midnight(ms, plus = 0) {
  const d = new Date(ms);
  return new Date(d.getFullYear(), d.getMonth(), d.getDate() + plus).getTime();
}

/** The day of a moment, for a list's header: today, tomorrow or its date. */
export function dayLabel(ms) {
  const d = new Date(ms), now = new Date();
  const diff = Math.round((new Date(d.toDateString()) - new Date(now.toDateString())) / 864e5);
  return diff === 0 ? t('time.today') : diff === 1 ? t('time.tomorrow') : d.toLocaleDateString(LOCALE, { weekday: 'short', day: 'numeric', month: 'short' });
}

/** The calendars a widget shows (its "calendars" option), as a test for an event; empty = all of them. */
export function fromCalendars(names) {
  const only = String(names || '').split(',').map((s) => s.trim().toLowerCase()).filter(Boolean);
  return (e) => !only.length || only.includes(String(e.calendar || '').toLowerCase());
}

// ---------------------------------------------------------------- joining an online meeting
// The agent finds the meeting's link in the event and keeps it. While a widget has its Join button on, the phone gets the
// service's name and an id for the event; the agent checks the widget that asks and opens the link it read itself.

const JOIN_EARLY_MS = 15 * 60_000;
let joinAfter = 0; // a second tap while the browser is starting would open the meeting twice

/** Whether an event has a meeting to join now: from a quarter of an hour before it starts until it ends. */
export const joinable = (e, now = Date.now()) => !!e.join && !!e.id && !e.allDay && e.start - now <= JOIN_EARLY_MS && e.end > now;

async function join(e, widget) {
  if (Date.now() < joinAfter) return;
  joinAfter = Date.now() + 10_000;
  const ctl = new AbortController();
  const timer = setTimeout(() => ctl.abort(), 8000);
  let opened = false;
  try {
    const r = await fetch(`${API}/calendar/join?id=${encodeURIComponent(e.id)}&widget=${encodeURIComponent(widget)}`,
      { method: 'POST', cache: 'no-store', headers: PANEL_HEADERS, signal: ctl.signal });
    opened = r.ok;
    toast(t(opened ? 'w.joinOpening' : 'w.joinFailed'), opened ? 'ok' : 'err');
  } catch (_) { toast(t('panel.pcNoAnswer'), 'err'); }
  finally { clearTimeout(timer); joinAfter = opened ? Date.now() + 3000 : 0; }
}

/** The button that joins an event's meeting; widget is "pageId/widgetId", whose option the agent checks. */
export function joinButton(e, widget, label = t('w.join')) {
  const b = h('button', 'join-btn', icon('video'), h('span', null, label));
  b.type = 'button';
  b.setAttribute('aria-label', t('w.joinNamed', { title: e.title }));
  b.addEventListener('click', (ev) => { ev.stopPropagation(); haptic(); join(e, widget); });
  return b;
}

// ---------------------------------------------------------------- the events of a month

// How often the events on screen are asked for again, and how many days of them: the six weeks a month's grid can have
// and the days after them, so that the list goes on past the end of the month.
const MONTH_AGAIN_MS = 120_000, MONTH_DAYS = 56, MAX_ROWS = 60;

/** Events by the day they are on (its midnight), each on every day it touches between the two times: all-day ones first. */
export function eventsByDay(events, from, to) {
  const days = new Map();
  for (const e of events) {
    // an event that ends at midnight is not on the day that starts then
    const last = Math.min(Math.max(e.start, e.end - 1), to - 1);
    for (let i = 0, at = Math.max(midnight(e.start), from); at <= last; at = midnight(Math.max(midnight(e.start), from), ++i)) {
      if (!days.has(at)) days.set(at, []);
      days.get(at).push(e);
    }
  }
  for (const list of days.values()) list.sort((a, b) => (b.allDay ? 1 : 0) - (a.allDay ? 1 : 0) || a.start - b.start);
  return days;
}

/** The colours of a day's dots: one for each event, at most three, those of different calendars first. */
export function dotColors(events) {
  const colors = events.map((e) => e.color || '#60a5fa');
  const first = colors.filter((c, i) => colors.indexOf(c) === i);
  return [...first, ...colors.filter((c, i) => colors.indexOf(c) !== i)].slice(0, 3);
}

/** What a Calendar widget with events shows: changed() runs when an answer brings something new. */
export function monthEvents(o, changed) {
  const wanted = fromCalendars(o.calendars);
  let from = 0, again = 0, days = null, state = 'reading', errors = [], last = '';
  const month = {
    version: 0,
    get state() { return state; },
    get errors() { return errors; },
    on: (day) => days?.get(day) || [],
    end: () => midnight(from, MONTH_DAYS),
    /** Asks for the weeks that start on this day, when they are not the ones shown or were read two minutes ago. */
    async want(day) {
      if (day !== from) { from = day; again = 0; days = null; state = 'reading'; errors = []; last = ''; month.version++; }
      if (Date.now() < again) return;
      again = Date.now() + MONTH_AGAIN_MS;
      let read;
      try { read = await api(`/calendar/month?from=${day}&to=${midnight(day, MONTH_DAYS)}`, 'GET', 8000); }
      catch (_) {
        if (day !== from) return;
        again = Date.now() + 15_000;
        // what was read stays: a month's events do not go stale in the time a computer is away
        if (days || state === 'failed') return;
        read = { state: 'failed' };
      }
      if (day !== from) return; // another month was asked for meanwhile
      if (read.state !== 'ok' && read.state !== 'outside' && read.state !== 'failed') again = Date.now() + 5000; // the agent is still reading
      const now = JSON.stringify(read);
      if (now === last) return;
      last = now;
      state = read.state;
      errors = read.errors || [];
      days = state === 'ok' ? eventsByDay(calendarEvents(read.events).filter(wanted), day, midnight(day, MONTH_DAYS)) : null;
      month.version++;
      changed();
    },
  };
  return month;
}

/** The rows of the list from a day on. all: also what is already over on that day, for a day that was tapped. */
export function dayRows(month, start, all, now = Date.now()) {
  if (month.state !== 'ok')
    return [h('div', 'cal-none', t(month.state === 'outside' ? 'w.calOutside' : month.state === 'failed' ? 'w.unavailable' : 'w.loading'))];
  const rows = [], seen = new Set();
  for (let i = 0, at = midnight(start); at < month.end() && rows.length < MAX_ROWS; at = midnight(start, ++i)) {
    // one that goes on for days is listed once, on the first of them
    const events = month.on(at).filter((e) => !seen.has(e) && (all || e.end > now));
    if (!events.length && i) continue;
    rows.push(h('div', 'ag-day', dayLabel(at)));
    if (!events.length) rows.push(h('div', 'cal-none', tp('No events')));
    for (const e of events) {
      seen.add(e);
      const row = h('div', 'ag-row' + (e.end <= now ? ' past' : !e.allDay && e.start <= now ? ' now' : ''),
        h('span', 'ag-dot'),
        h('span', 'ag-time', e.allDay ? tp('all day') : e.start < at ? tpv('until {time}', { time: fmtHM(new Date(e.end)) }) : fmtHM(new Date(e.start))),
        h('span', 'ag-title', e.title, e.location ? h('small', null, ' · ' + e.location) : null));
      row.style.setProperty('--c', e.color || '#60a5fa');
      rows.push(row);
    }
  }
  return rows;
}
