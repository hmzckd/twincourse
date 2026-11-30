import http from 'k6/http';
import { check, sleep } from 'k6';
import exec from 'k6/execution';
import { Counter, Trend } from 'k6/metrics';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5100';
const RATE = Number(__ENV.RATE || 50);
const SECONDS = Number(__ENV.SECONDS || 60);
const WARMUP_SECONDS = 15;
const RESULT = __ENV.RESULT || 'enrollment';

const timeToFinal = new Trend('enrollment_time_to_final', true);
const postDuration = new Trend('enrollment_post_duration', true);
const confirmed = new Counter('enrollments_confirmed');
const notFinal = new Counter('enrollments_not_final_after_30s');

export const options = {
  scenarios: {
    warmup: {
      executor: 'constant-arrival-rate',
      rate: 10,
      timeUnit: '1s',
      duration: `${WARMUP_SECONDS}s`,
      preAllocatedVUs: 20,
      maxVUs: 200,
    },
    measure: {
      executor: 'constant-arrival-rate',
      startTime: `${WARMUP_SECONDS}s`,
      rate: RATE,
      timeUnit: '1s',
      duration: `${SECONDS}s`,
      preAllocatedVUs: RATE * 2,
      maxVUs: RATE * 20,
    },
  },
  summaryTrendStats: ['p(50)', 'p(95)', 'p(99)', 'max'],
};

const json = { headers: { 'Content-Type': 'application/json' } };

export function setup() {
  const courses = [];
  for (let i = 0; i < 20; i++) {
    const body = JSON.stringify({ title: `Bench course ${i}`, priceCredits: 10, capacity: 10000 });
    courses.push(http.post(`${BASE_URL}/api/courses`, body, json).json('id'));
  }
  sleep(1);
  return { courses };
}

export default function (data) {
  const studentId = crypto.randomUUID();
  const courseId = data.courses[exec.scenario.iterationInTest % data.courses.length];
  http.post(`${BASE_URL}/api/students/${studentId}/wallet/top-ups`, JSON.stringify({ amount: 100 }),
    { ...json, tags: { name: 'POST /api/students/{id}/wallet/top-ups' } });

  const measuring = exec.scenario.name === 'measure';
  const started = Date.now();
  const response = http.post(`${BASE_URL}/api/enrollments`, JSON.stringify({ studentId, courseId }), json);
  if (measuring) {
    postDuration.add(response.timings.duration);
  }
  if (!check(response, { 'enrollment accepted': (r) => r.status === 202 })) {
    return;
  }

  let enrollment = response.json();
  let wait = 0.01;
  while (enrollment.status === 'PENDING' && Date.now() - started < 30000) {
    sleep(wait);
    wait = Math.min(wait * 2, 0.2);
    enrollment = http.get(`${BASE_URL}/api/enrollments/${enrollment.id}`, { tags: { name: 'GET /api/enrollments/{id}' } }).json();
  }

  if (!measuring) {
    return;
  }

  if (enrollment.status === 'PENDING') {
    notFinal.add(1);
    return;
  }

  timeToFinal.add(Date.now() - started);
  if (enrollment.status === 'CONFIRMED') {
    confirmed.add(1);
  }
}

export function handleSummary(data) {
  const trend = (name) => data.metrics[name] ? data.metrics[name].values : {};
  const count = (name) => data.metrics[name] ? data.metrics[name].values.count : 0;
  const final = trend('enrollment_time_to_final');
  const post = trend('enrollment_post_duration');
  const ms = (v) => (v === undefined ? '-' : `${v.toFixed(1)} ms`);
  const lines = [
    `${BASE_URL}, ${RATE} enrollments/s for ${SECONDS} s (after ${WARMUP_SECONDS} s of warm-up)`,
    `  POST /api/enrollments    p50 ${ms(post['p(50)'])}  p95 ${ms(post['p(95)'])}  p99 ${ms(post['p(99)'])}`,
    `  time to final status     p50 ${ms(final['p(50)'])}  p95 ${ms(final['p(95)'])}  p99 ${ms(final['p(99)'])}  max ${ms(final.max)}`,
    `  confirmed                ${count('enrollments_confirmed')} (${(count('enrollments_confirmed') / SECONDS).toFixed(1)}/s)`,
    `  still PENDING after 30 s ${count('enrollments_not_final_after_30s')}`,
    `  failed HTTP requests     ${(trend('http_req_failed').rate * 100 || 0).toFixed(2)} %`,
    '',
  ];
  return {
    stdout: lines.join('\n'),
    [`/bench/results/${RESULT}.json`]: JSON.stringify(data, null, 2),
  };
}
