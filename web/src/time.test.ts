import { expect, test } from 'vitest';
import { addDays, formatTime, today, toUtc } from './time';

test.each([
  ['2027-01-15', '20:00', 'Europe/Lisbon', '2027-01-15T20:00:00.000Z'],
  ['2027-07-15', '20:00', 'Europe/Lisbon', '2027-07-15T19:00:00.000Z'],
  ['2027-07-15', '20:00', 'Atlantic/Azores', '2027-07-15T20:00:00.000Z'],
  ['2027-03-28', '02:30', 'Europe/Lisbon', '2027-03-28T01:30:00.000Z'], // just after the clocks go forward
  ['2027-07-15', '20:00', 'America/New_York', '2027-07-16T00:00:00.000Z'],
])('%s %s in %s', (date, time, timeZone, expected) => {
  expect(toUtc(date, time, timeZone)).toBe(expected);
});

test('shows times at the restaurant', () => {
  expect(formatTime('2027-07-15T19:00:00Z', 'Europe/Lisbon')).toBe('20:00');
});

test('today depends on the restaurant', () => {
  const now = new Date('2027-07-15T23:30:00Z');
  expect(today('Europe/Lisbon', now)).toBe('2027-07-16');
  expect(today('Atlantic/Azores', now)).toBe('2027-07-15');
});

test('adds days across months', () => {
  expect(addDays('2027-02-28', 1)).toBe('2027-03-01');
  expect(addDays('2027-01-01', -1)).toBe('2026-12-31');
});
