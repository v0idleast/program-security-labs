"""Exercise the supplied educational server with the assigned reader only."""
import argparse
import getpass
import json
import subprocess
import sys
import time
from pathlib import Path
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

from library_client import LibraryClient

HERE = Path(__file__).parent
CLIENT_ID = 'hibiscus-20'


def run(server, secret, port):
    base = f'http://127.0.0.1:{port}'
    def call(route, method='GET', body=None, token=None):
        headers = {'Content-Type': 'application/json'} if body is not None else {}
        if token:
            headers['Authorization'] = 'Bearer ' + token
        request = Request(base + route, method=method, headers=headers,
                          data=json.dumps(body).encode() if body is not None else None)
        try:
            response = urlopen(request, timeout=5)
        except HTTPError as error:
            response = error
        with response:
            raw = response.read()
            content_type = response.headers.get('Content-Type', '')
            data = json.loads(raw) if 'json' in content_type else raw.decode()
            return response.code, dict(response.headers), data

    with subprocess.Popen([sys.executable, '-B', '-u', str(server), str(port)], cwd=HERE,
                          stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL) as process:
        try:
            for _ in range(40):
                try:
                    if call('/')[0] == 200:
                        break
                except (OSError, URLError):
                    if process.poll() is not None:
                        raise RuntimeError(f'Server exited: {process.returncode}')
                    time.sleep(0.1)
            else:
                raise RuntimeError('Server did not start')
            print(f'Original server: {server.name}; listening at {base}')
            result = {'base': base, 'public': {}}
            for route in ('/', '/doc', '/coffee_maker', '/auth/token', '/whoami'):
                status, headers, body = call(route)
                result['public'][route] = {'status': status, 'headers': {k: v for k, v in headers.items() if k.lower() in ('allow', 'access-control-allow-origin', 'content-type')},
                                           'body': body if route != '/doc' else '(HTML documentation)'}
                print('GET', route, status)
            assert [entry['status'] for entry in result['public'].values()] == [200, 200, 418, 405, 401]
            result['invalid_auth'] = call('/auth/token', 'POST', {'client_id': CLIENT_ID, 'client_secret': 'incorrect'})[::2]
            assert result['invalid_auth'][0] == 401
            status, _, auth = call('/auth/token', 'POST', {'client_id': CLIENT_ID, 'client_secret': secret})
            assert status == 200 and auth['variant'] == 20 and auth['token_type'] == 'Bearer'
            token = auth['access_token']
            result['auth'] = {'status': status, 'token_length': len(token), **{k: v for k, v in auth.items() if k != 'access_token'}}
            print('POST /auth/token: invalid secret 401; assigned secret 200; token length', len(token))
            result['protected'] = {}
            for route in ('/whoami', '/api/books', '/api/loans', '/api/summary'):
                status, _, body = call(route, token=token)
                assert status == 200
                result['protected'][route] = body
                print('GET', route, status)
            books = result['protected']['/api/books']['books']
            own_route = '/api/books/' + books[0]['id']
            status, _, body = call(own_route, token=token)
            assert status == 200
            result['own_book'] = {'route': own_route, 'status': status, 'body': body}
            missing_route = '/api/books/BK-20-99'
            status, _, body = call(missing_route, token=token)
            assert status == 404
            result['missing_book'] = {'route': missing_route, 'status': status, 'body': body}
            print('GET', own_route, 200, '; GET', missing_route, 404)

            client = LibraryClient(base, CLIENT_ID, secret)
            first_report = client.report()
            assert first_report == result['protected']
            assert client.get(own_route) == result['own_book']['body']
            print('PASS: own client returns all four data sets and individual book')
            old_token = client.token
            client.expires_at = 0
            assert client.get('/whoami') == first_report['/whoami'] and client.token != old_token
            print('PASS: own client renews token before expiry')
            client.token = 'invalid-local-test-token'
            assert client.get('/whoami') == first_report['/whoami'] and client.token != 'invalid-local-test-token'
            print('PASS: own client re-authenticates after 401')
            (HERE / 'live_results.json').write_text(json.dumps(result, ensure_ascii=False, indent=2) + '\n')
        finally:
            process.terminate()
            process.wait(timeout=5)

if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('server', type=Path)
    parser.add_argument('--port', type=int, default=18080)
    args = parser.parse_args()
    run(args.server.resolve(), getpass.getpass('Assigned client secret: '), args.port)
