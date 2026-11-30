import http from 'k6/http';
import { sleep } from 'k6';
import { Counter } from 'k6/metrics';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5100';
const RACES = Number(__ENV.RACES || 30);
const RESULT = __ENV.RESULT || 'seat-race';
const SEATS = 3;
const PRICE = 100;

const sold = [0, 1, 2, 3].map((n) => new Counter(`races_with_${n}_of_${SEATS}_seats_sold`));

export const options = {
  scenarios: {
    race: { executor: 'shared-iterations', vus: 1, iterations: RACES, maxDuration: '10m' },
  },
};

const json = { headers: { 'Content-Type': 'application/json' } };

export default function () {
  const course = http.post(`${BASE_URL}/api/courses`,
    JSON.stringify({ title: 'Seat race', priceCredits: PRICE, capacity: SEATS }), json).json('id');
  const credits = [PRICE, PRICE, PRICE, PRICE, PRICE / 2, PRICE / 2, PRICE / 2, PRICE / 2];
  const students = credits.map(() => crypto.randomUUID());
  http.batch(students.map((id, i) => ['POST', `${BASE_URL}/api/students/${id}/wallet/top-ups`,
    JSON.stringify({ amount: credits[i] }), { ...json, tags: { name: 'POST /api/students/{id}/wallet/top-ups' } }]));
  sleep(0.5);

  const accepted = http.batch(students.map((id) => ['POST', `${BASE_URL}/api/enrollments`,
    JSON.stringify({ studentId: id, courseId: course }), json])).map((r) => r.json());

  let pending = accepted.filter((e) => e.status === 'PENDING').map((e) => e.id);
  let confirmed = accepted.filter((e) => e.status === 'CONFIRMED').length;
  const started = Date.now();
  let wait = 0.01;
  while (pending.length > 0 && Date.now() - started < 30000) {
    sleep(wait);
    wait = Math.min(wait * 2, 0.2);
    const polled = http.batch(pending.map((id) => ['GET', `${BASE_URL}/api/enrollments/${id}`, null,
      { tags: { name: 'GET /api/enrollments/{id}' } }])).map((r) => r.json());
    confirmed += polled.filter((e) => e.status === 'CONFIRMED').length;
    pending = polled.filter((e) => e.status === 'PENDING').map((e) => e.id);
  }

  sold[confirmed].add(1);
}

export function handleSummary(data) {
  const lines = [`${BASE_URL}, ${RACES} races: 4 students who can pay and 4 who cannot, ${SEATS} seats`];
  for (let n = SEATS; n >= 0; n--) {
    const metric = data.metrics[`races_with_${n}_of_${SEATS}_seats_sold`];
    lines.push(`  ${n} of ${SEATS} seats sold: ${metric ? metric.values.count : 0} races`);
  }
  lines.push('');
  return {
    stdout: lines.join('\n'),
    [`/bench/results/${RESULT}.json`]: JSON.stringify(data, null, 2),
  };
}
