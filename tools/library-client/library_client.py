"""Client for the educational library REST API: client credentials and a Bearer token."""
import argparse
import getpass
import json
import time
from urllib.error import HTTPError
from urllib.request import Request, urlopen


class LibraryClient:
    def __init__(self, base_url, client_id, secret):
        self.base_url = base_url.rstrip('/')
        self.client_id = client_id
        self.secret = secret
        self.token = None
        self.expires_at = 0

    def authenticate(self):
        data = json.dumps({'client_id': self.client_id, 'client_secret': self.secret}).encode()
        request = Request(self.base_url + '/auth/token', data=data,
                          headers={'Content-Type': 'application/json'})
        with urlopen(request, timeout=10) as response:
            payload = json.load(response)
        self.token = payload['access_token']
        self.expires_at = time.monotonic() + payload['expires_in']

    def get(self, route):
        for attempt in range(2):
            if not self.token or time.monotonic() >= self.expires_at - 30:
                self.authenticate()
            request = Request(self.base_url + route, headers={'Authorization': 'Bearer ' + self.token})
            try:
                with urlopen(request, timeout=10) as response:
                    return json.load(response)
            except HTTPError as error:
                if error.code != 401 or attempt == 1:
                    raise
                error.close()
                self.token = None

    def report(self):
        return {route: self.get(route) for route in ('/whoami', '/api/books', '/api/loans', '/api/summary')}


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--url', default='http://127.0.0.1:8080')
    parser.add_argument('--client-id', default='hibiscus-20')
    parser.add_argument('--book-id')
    args = parser.parse_args()
    client = LibraryClient(args.url, args.client_id, getpass.getpass('Client secret: '))
    result = client.report()
    if args.book_id:
        result['/api/books/' + args.book_id] = client.get('/api/books/' + args.book_id)
    print(json.dumps(result, ensure_ascii=False, indent=2))
