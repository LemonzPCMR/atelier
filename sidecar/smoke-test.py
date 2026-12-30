import json
import os
import pathlib
import queue
import re
import secrets
import subprocess
import sys
import threading
import tempfile
import urllib.request
import urllib.error

binary = pathlib.Path(sys.argv[1]).resolve()
subprocess.run([str(binary), '--selftest-rpf'], check=True, timeout=60)
env = dict(os.environ, FG_SIDECAR_TOKEN=secrets.token_hex(32))
env.pop('FG_SIDECAR_DEV_PORT', None)
env.pop('FG_SIDECAR_PARENT_PID', None)
with subprocess.Popen([str(binary)], env=env, stdout=subprocess.PIPE, text=True) as proc:
    lines = queue.Queue()
    threading.Thread(target=lambda: lines.put(proc.stdout.readline()), daemon=True).start()
    try:
        line = lines.get(timeout=60)
        match = re.fullmatch(r'FG_SIDECAR_READY port=(\d+)', line.strip())
        if not match or not 0 < int(match[1]) < 65536:
            raise RuntimeError(f'Invalid startup handshake: {line!r}')
        url = f'http://127.0.0.1:{match[1]}/health'
        with urllib.request.urlopen(url, timeout=10) as response:
            payload = json.load(response)
            assert response.status == 200 and isinstance(payload, dict), payload
        print('Native sidecar health response:', payload)
        info_url = url.removesuffix('/health') + '/info'
        try:
            urllib.request.urlopen(info_url, timeout=10)
        except urllib.error.HTTPError as exc:
            assert exc.code == 401, exc.code
        else:
            raise AssertionError('Unauthenticated /info unexpectedly succeeded')
        request = urllib.request.Request(info_url, headers={'x-fg-atelier-token': env['FG_SIDECAR_TOKEN']})
        with urllib.request.urlopen(request, timeout=10) as response:
            info = json.load(response)
        print('Authenticated sidecar info:', info)
        probe = [value for key, value in info.items() if 'codewalker' in key.lower()]
        assert probe == [True], f'CodeWalker assembly probe failed: {info}'
        base = url.removesuffix('/health')
        def post(route, body, expected=200):
            req = urllib.request.Request(base + route, data=json.dumps(body).encode(),
                headers={'Content-Type': 'application/json', 'x-fg-atelier-token': env['FG_SIDECAR_TOKEN']})
            try:
                with urllib.request.urlopen(req, timeout=20) as response:
                    assert response.status == expected, response.status
                    return json.load(response)
            except urllib.error.HTTPError as exc:
                assert exc.code == expected, (route, exc.code, exc.read())
                return json.load(exc)
        with tempfile.TemporaryDirectory(prefix='Atelier clothing ') as root:
            folder = pathlib.Path(root) / 'Mixed Case ü'
            folder.mkdir()
            result = post('/import/scan', {'folderPath': str(folder)})
            assert isinstance(result, dict), result
            for extension in ('ydd', 'ytd'):
                asset = folder / ('test.' + extension.upper())
                asset.touch()
                result = post('/parse/' + extension, {'path': str(asset)}, 400)
                assert result['error'] == 'file_empty', result
                asset.write_bytes(b'not a GTA resource')
                result = post('/parse/' + extension, {'path': str(asset)}, 400)
                assert result['error'] == 'parse_failed', result
                asset.unlink()
                result = post('/parse/' + extension, {'path': str(asset)}, 400)
                assert result['error'] == 'file_not_found', result
            groups = ['Pack', 'pack'] if sys.platform.startswith('linux') else ['Pack']
            for name in groups:
                stream = folder / name
                stream.mkdir()
                for filename in ('jbib_000_u.YDD', 'jbib_diff_000_a_uni.YTD', 'jbib_000_u.YLD'):
                    (stream / filename).touch()
            result = post('/import/scan', {'folderPath': str(folder)})
            entries = result['entries']
            assert len(entries) == len(groups), result
            for entry in entries:
                assert entry['guessedType'] == 'jbib' and entry['guessedDrawableId'] == 0, entry
                assert len(entry['textures']) == 1 and entry['yldPath'], entry
                parent = pathlib.Path(entry['yddPath']).parent
                assert pathlib.Path(entry['textures'][0]['path']).parent == parent, entry
                assert pathlib.Path(entry['yldPath']).parent == parent, entry
            physics = folder / 'Physics'
            physics.mkdir()
            for filename in ('jbib_000.yld', 'jbib_000_u.ydd', 'jbib_000_u.yld',
                             'jbib_999_u.yld', 'uppr_001_u.ydd', 'uppr_001.yld',
                             'lowr_002_u.ydd', 'lowr_002_r.ydd', 'lowr_002.yld'):
                (physics / filename).touch()
            result = post('/import/scan', {'folderPath': str(physics)})
            by_name = {pathlib.Path(e['yddPath']).name: e for e in result['entries']}
            assert len(by_name) == 4, result
            assert pathlib.Path(by_name['jbib_000_u.ydd']['yldPath']).name == 'jbib_000_u.yld', result
            assert pathlib.Path(by_name['uppr_001_u.ydd']['yldPath']).name == 'uppr_001.yld', result
            assert not by_name['lowr_002_u.ydd'].get('yldPath'), result
            assert not by_name['lowr_002_r.ydd'].get('yldPath'), result
            unmatched = {pathlib.Path(w['params']['file']).name for w in result['warnings']
                         if w['code'] == 'scan_yld_unmatched'}
            assert unmatched == {'jbib_000.yld', 'jbib_999_u.yld', 'lowr_002.yld'}, result
            print('YLD exact priority, fallback, ambiguity and unmatched checks passed')
            metadata = folder / 'Metadata'
            metadata.mkdir()
            for filename in ('jbib_000_u.YDD', 'jbib_000_u_1.YDD', 'jbib_000_u.YLD', 'jbib_diff_000_a_uni.YTD'):
                (metadata / filename).touch()
            (metadata / 'pack-metadata.json').write_text(json.dumps({'drawables': [{
                'exportYddName': 'jbib_000_u.ydd', 'componentId': 11, 'drawableId': 0,
                'exportYtdNames': ['jbib_diff_000_a_uni.ytd']
            }]}), encoding='utf-8')
            result = post('/import/scan', {'folderPath': str(metadata)})
            assert len(result['entries']) == 1, result
            entry = result['entries'][0]
            assert pathlib.Path(entry['firstPersonPath']).name == 'jbib_000_u_1.YDD', entry
            assert pathlib.Path(entry['yldPath']).name == 'jbib_000_u.YLD', entry
            assert len(entry['textures']) == 1, entry
            print('Native filesystem and parser error handling checks passed')
    finally:
        proc.terminate()
        try:
            proc.wait(timeout=10)
        except subprocess.TimeoutExpired:
            proc.kill()
            proc.wait()
