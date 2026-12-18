"""Client regression tests using captured variant 20 server response schemas."""
import io
import json
import unittest
from unittest.mock import patch
from pathlib import Path
from urllib.error import HTTPError
from library_client import LibraryClient

CAPTURE = json.loads((Path(__file__).parent / 'live_results.json').read_text())
WATERMARK = CAPTURE['auth']['watermark']
RESPONSES = {**CAPTURE['protected'], CAPTURE['own_book']['route']: CAPTURE['own_book']['body']}



class FixtureTransport:
    def __init__(self):
        self.requests = []
        self.reject_once = False

    def __call__(self, request, timeout):
        self.requests.append(request)
        route = request.full_url.removeprefix('http://127.0.0.1:8080')
        if route == '/auth/token':
            if json.loads(request.data) != {'client_id': 'hibiscus-20', 'client_secret': 'fixture-secret'}:
                raise HTTPError(request.full_url, 401, 'invalid_client', {}, None)
            data = {'access_token': 'fixture-token', 'token_type': 'Bearer', 'expires_in': 1800,
                    'variant': 20, 'watermark': WATERMARK}
        else:
            if self.reject_once or request.get_header('Authorization') != 'Bearer fixture-token':
                self.reject_once = False
                raise HTTPError(request.full_url, 401, 'unauthorized', {}, None)
            if route not in RESPONSES:
                raise HTTPError(request.full_url, 404, 'not_found', {}, None)
            data = RESPONSES[route]
        return io.BytesIO(json.dumps(data).encode())


class ClientTest(unittest.TestCase):
    def setUp(self):
        self.transport = FixtureTransport()
        self.client = LibraryClient('http://127.0.0.1:8080', 'hibiscus-20', 'fixture-secret')
        patcher = patch('library_client.urlopen', side_effect=self.transport)
        patcher.start()
        self.addCleanup(patcher.stop)

    def test_authentication_and_bearer_requests(self):
        self.assertEqual(self.client.report()['/api/summary']['active_loans'], 2)
        self.assertEqual(len(self.transport.requests), 5)
        self.assertEqual(self.transport.requests[0].get_header('Content-type'), 'application/json')
        for request in self.transport.requests[1:]:
            self.assertEqual(request.get_header('Authorization'), 'Bearer fixture-token')

    def test_individual_book(self):
        self.assertEqual(self.client.get(CAPTURE['own_book']['route'])['owner_variant'], 20)

    def test_foreign_book(self):
        with self.assertRaises(HTTPError) as cm:
            self.client.get('/api/books/BK-17-01')
        self.assertEqual(cm.exception.code, 404)
        cm.exception.close()

    def test_wrong_secret(self):
        self.client.secret = 'wrong'
        with self.assertRaises(HTTPError) as cm:
            self.client.authenticate()
        self.assertEqual(cm.exception.code, 401)
        cm.exception.close()

    def test_renew_after_401(self):
        self.client.authenticate()
        self.transport.reject_once = True
        self.assertEqual(self.client.get('/whoami')['reader_id'], 'R-020')
        self.assertEqual(len(self.transport.requests), 4)

    def test_renew_before_expiry(self):
        self.client.authenticate()
        self.client.expires_at = 0
        self.assertEqual(self.client.get('/whoami')['variant'], 20)
        self.assertEqual(len(self.transport.requests), 3)


if __name__ == '__main__':
    unittest.main(verbosity=2)
