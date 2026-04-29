import http from 'k6/http';
import { check } from 'k6';

export const options = {
    scenarios: {
        concurrency_test: {
            executor: 'per-vu-iterations',
            vus: 20,
            iterations: 5,
            maxDuration: '30s',
        },
    },
};

export default function () {
    const payload = JSON.stringify({
        eventId: __ENV.EVENT_ID,
        ticketTypeId: __ENV.TICKET_TYPE_ID,
        quantity: 1
    });

    const res = http.post('http://localhost:5000/api/bookings', payload, {
        headers: {
            'Content-Type': 'application/json',
            'Authorization': `Bearer ${__ENV.TOKEN}`,
        },
    });

    check(res, {
        'is success (201)': (r) => r.status === 201,
        'is conflict or error (409/400)': (r) => r.status === 409 || r.status === 400,
    });
}