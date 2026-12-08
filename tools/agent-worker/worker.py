import base64
import io
import http.server
import threading
import json
import os
import pathlib
import selectors
import signal
import subprocess
import sys
import tarfile
import time


def safe_path(root, value):
    if value == '.':
        return root
    path = pathlib.PurePosixPath(value)
    if path.is_absolute() or '..' in path.parts or '\\' in value or not path.parts:
        raise ValueError('Ruta relativa invalida')
    target = root.joinpath(*path.parts)
    if any(p.is_symlink() for p in [target, *target.parents] if p != root.parent):
        raise ValueError('Enlaces no permitidos')
    target.resolve().relative_to(root.resolve())
    return target


def restore(root, encoded, limit, max_files):
    raw = base64.b64decode(encoded, validate=True) if encoded else b''
    if len(raw) > limit:
        raise ValueError('Snapshot demasiado grande')
    if not raw:
        return
    total = 0
    count = 0
    with tarfile.open(fileobj=io.BytesIO(raw), mode='r:') as archive:
        for member in archive:
            count += 1
            total += member.size
            if count > max_files or total > limit or not (member.isfile() or member.isdir()):
                raise ValueError('Snapshot invalido')
            target = safe_path(root, member.name)
            if member.isdir():
                target.mkdir(parents=True, exist_ok=True)
            else:
                target.parent.mkdir(parents=True, exist_ok=True)
                with archive.extractfile(member) as source, target.open('wb') as destination:
                    while chunk := source.read(65536):
                        destination.write(chunk)
                target.chmod(0o700 if member.mode & 0o111 else 0o600)


def ownership(root, writable):
    for folder, directories, files in os.walk(root, topdown=False, followlinks=False):
        for name in [*directories, *files]:
            item = pathlib.Path(folder) / name
            if item.is_symlink():
                raise ValueError('Enlaces no permitidos')
            mode = item.stat().st_mode
            os.chown(item, 65534 if writable else 0, 65534 if writable else 0)
            item.chmod((0o700 if writable else 0o555) if item.is_dir() or mode & 0o111 else (0o600 if writable else 0o444))
    os.chown(root, 65534 if writable else 0, 65534 if writable else 0)
    root.chmod(0o700 if writable else 0o555)


def snapshot(root, limit, max_files):
    buffer = io.BytesIO()
    count = 0
    total = 0
    with tarfile.open(fileobj=buffer, mode='w') as archive:
        for folder, directories, files in os.walk(root, followlinks=False):
            for name in sorted([*directories, *files]):
                item = pathlib.Path(folder) / name
                if item.is_symlink() or not (item.is_file() or item.is_dir()):
                    raise ValueError('El espacio contiene enlaces o archivos especiales')
                count += 1
                total += item.stat().st_size if item.is_file() else 0
                if count > max_files or total > limit:
                    raise ValueError('El espacio supera su limite')
                archive.add(item, arcname=item.relative_to(root).as_posix(), recursive=False)
                if buffer.tell() > limit:
                    raise ValueError('Snapshot demasiado grande')
    if buffer.tell() > limit:
        raise ValueError('Snapshot demasiado grande')
    return base64.b64encode(buffer.getvalue()).decode('ascii')


def execute(arguments, cwd, env, seconds, output_limit):
    process = subprocess.Popen(arguments, cwd=cwd, env=env, stdout=subprocess.PIPE,
                               stderr=subprocess.PIPE, start_new_session=True)
    streams = selectors.DefaultSelector()
    streams.register(process.stdout, selectors.EVENT_READ, 'salida')
    streams.register(process.stderr, selectors.EVENT_READ, 'error')
    captured = {'salida': bytearray(), 'error': bytearray()}
    deadline = time.monotonic() + seconds
    timed_out = False
    truncated = False
    try:
        while streams.get_map():
            if time.monotonic() >= deadline:
                timed_out = True
                break
            for key, _ in streams.select(timeout=min(0.1, max(0, deadline - time.monotonic()))):
                chunk = os.read(key.fileobj.fileno(), 65536)
                if not chunk:
                    streams.unregister(key.fileobj)
                    continue
                remaining = output_limit - sum(len(x) for x in captured.values())
                captured[key.data].extend(chunk[:max(0, remaining)])
                if len(chunk) > remaining:
                    truncated = True
                    break
            if truncated:
                break
    finally:
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
        process.wait()
        streams.close()
        process.stdout.close()
        process.stderr.close()
    return {'codigoSalida': process.returncode, 'tiempoAgotado': timed_out,
            'salidaTruncada': truncated,
            **{key: value.decode('utf-8', errors='replace') for key, value in captured.items()}}


def git_operation(request, root, parameters):
    repo = parameters['repositorioId']
    limit = request['maxBytesGit']
    exchange_lock = threading.Lock()

    class Gateway(http.server.BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass

        def do_GET(self):
            self.forward()

        def do_POST(self):
            self.forward()

        def forward(self):
            prefix = '/' + repo
            if not self.path.startswith(prefix + '/') or self.headers.get('Transfer-Encoding'):
                self.send_error(403)
                return
            length = int(self.headers.get('Content-Length', '0'))
            if length < 0 or length > limit:
                self.send_error(413)
                return
            with exchange_lock:
                message = {'git': {'repositorioId': repo, 'metodo': self.command,
                    'ruta': self.path[len(prefix):], 'cuerpo': base64.b64encode(self.rfile.read(length)).decode('ascii')}}
                print(json.dumps(message), flush=True)
                response = json.loads(sys.stdin.readline())
            body = base64.b64decode(response['cuerpo'], validate=True)
            self.send_response(response['estado'])
            self.send_header('Content-Type', response['tipoContenido'])
            self.send_header('Content-Length', str(len(body)))
            self.end_headers()
            self.wfile.write(body)

    gateway = http.server.HTTPServer(('127.0.0.1', 0), Gateway)
    thread = threading.Thread(target=gateway.serve_forever, daemon=True)
    thread.start()
    url = 'http://127.0.0.1:' + str(gateway.server_port) + '/' + repo
    directory = safe_path(root, parameters.get('directorio') or 'repo')
    env = {'PATH': os.environ.get('PATH', os.defpath), 'HOME': str(root), 'TMPDIR': str(root),
           'GIT_TERMINAL_PROMPT': '0', 'GIT_CONFIG_NOSYSTEM': '1', 'GIT_CONFIG_GLOBAL': '/dev/null'}
    git = ['git', '-c', 'core.hooksPath=/dev/null', '-c', 'protocol.file.allow=never',
           '-c', 'protocol.ext.allow=never', '-c', 'http.followRedirects=false', '-c', 'credential.helper=',
           '-c', 'http.proxy=', '-c', 'http.postBuffer=' + str(limit)]
    action = request['operacion']
    try:
        if action == 'git_clonar':
            return execute(git + ['clone', '--', url, str(directory)], root, env, request['segundos'], request['maxSalida'])
        branch = parameters.get('rama')
        if not branch or branch.startswith('-'):
            raise ValueError('Rama obligatoria')
        validation = execute(['git', 'check-ref-format', 'refs/heads/' + branch], root, env, request['segundos'], request['maxSalida'])
        if validation['codigoSalida'] != 0:
            raise ValueError('Rama invalida')
        if action == 'git_actualizar':
            return execute(git + ['-C', str(directory), 'fetch', url, 'refs/heads/' + branch], root, env,
                           request['segundos'], request['maxSalida'])
        if action == 'git_publicar':
            return execute(git + ['-C', str(directory), 'push', url, 'HEAD:refs/heads/' + branch], root, env,
                           request['segundos'], request['maxSalida'])
        raise ValueError('Operacion Git no soportada')
    finally:
        gateway.shutdown()
        gateway.server_close()
        thread.join()


def operate(request, roots):
    parameters = request['parametros']
    root = roots[parameters['recursoId']]
    action = request['operacion']
    if action.startswith('git_'):
        return git_operation(request, root, parameters)
    if action == 'ejecutar':
        arguments = parameters['argumentos']
        if not arguments or arguments[0] not in request['comandos']:
            raise ValueError('Comando no autorizado')
        cwd = root if not parameters.get('directorio') else safe_path(root, parameters['directorio'])
        environment = {'PATH': os.environ.get('PATH', os.defpath), 'HOME': str(root), 'TMPDIR': str(root)}
        environment.update(request['variables'])
        return execute(arguments, cwd, environment, request['segundos'], request['maxSalida'])
    path = safe_path(root, parameters.get('ruta') or '.')
    if action == 'leer':
        with path.open('rb') as source:
            content = source.read(request['maxSalida'] + 1)
        if len(content) > request['maxSalida']:
            raise ValueError('Archivo demasiado grande para una respuesta')
        return {'contenido': content.decode('utf-8')}
    if action == 'escribir':
        content = parameters['contenido'].encode('utf-8')
        if len(content) > request['maxSalida']:
            raise ValueError('Contenido demasiado grande')
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(content)
        return {'bytes': len(content)}
    if action == 'listar':
        entries = []
        for item in path.iterdir():
            if len(entries) >= request['maxArchivos']:
                raise ValueError('Demasiados archivos')
            entries.append({'nombre': item.name, 'directorio': item.is_dir(), 'enlace': item.is_symlink()})
        return {'archivos': sorted(entries, key=lambda x: x['nombre'])}
    raise ValueError('Operacion no soportada')


def main():
    request = json.loads(sys.stdin.readline())
    signal.alarm(request['segundos'])
    roots = {}
    for resource in request['recursos']:
        root = pathlib.Path('/workspace') / resource['id']
        root.mkdir()
        restore(root, resource['snapshot'], request['maxSnapshot'], request['maxArchivos'])
        ownership(root, resource['escritura'])
        roots[resource['id']] = root
    os.setgroups([])
    os.setgid(65534)
    os.setuid(65534)
    try:
        result = {'correcto': True, 'datos': operate(request, roots)}
    except (ValueError, OSError, KeyError, UnicodeError) as error:
        result = {'correcto': False, 'error': str(error)}
    try:
        os.kill(-1, signal.SIGKILL)
    except ProcessLookupError:
        pass
    while True:
        try:
            os.waitpid(-1, 0)
        except ChildProcessError:
            break
    snapshots = {}
    for resource in request['recursos']:
        if resource['escritura']:
            snapshots[resource['id']] = snapshot(roots[resource['id']], request['maxSnapshot'], request['maxArchivos'])
    print(json.dumps({'resultado': result, 'snapshots': snapshots}, ensure_ascii=True), flush=True)


if __name__ == '__main__':
    main()
