import json
import os
import pathlib
import queue
import re
import secrets
import subprocess
import sys
import threading
import urllib.request

binary = pathlib.Path(sys.argv[1]).resolve()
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
    finally:
        proc.terminate()
        try:
            proc.wait(timeout=10)
        except subprocess.TimeoutExpired:
            proc.kill()
            proc.wait()
