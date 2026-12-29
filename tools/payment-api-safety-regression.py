"""Run only against a local explicitly InMemory server without Zarinpal config
and without Payments:AllowDevelopmentMockCheckout, never a deployed site."""
import json
import urllib.error
import urllib.parse
import urllib.request
import uuid

base = 'http://127.0.0.1:5261/'
if urllib.parse.urlparse(base).hostname not in ('127.0.0.1', 'localhost', '::1'):
    raise RuntimeError('local only')
request = urllib.request.Request(base + 'api/v1/checkout', method='POST',
    headers={'Content-Type': 'application/json'}, data=json.dumps({
        'requestId': str(uuid.uuid4()), 'sessionKey': 'guest-protect-123',
        'billingName': 'Test Buyer', 'billingEmail': 'buyer@example.test',
        'billingMobile': '09120000000', 'expectedTotalToman': 1000
    }).encode())
try:
    with urllib.request.urlopen(request) as response:
        raise AssertionError(f'Unexpected success: {response.status}')
except urllib.error.HTTPError as exc:
    payload = json.load(exc)
    assert exc.code == 503 and payload.get('code') == 'payment_gateway_unavailable', (exc.code, payload)
    print('Public checkout returns 503 while the gateway is unconfigured: PASS (InMemory)')
