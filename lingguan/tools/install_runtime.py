#!/usr/bin/env python3
"""Restore an explicitly supplied, project-owned asset overlay. Never downloads."""
from argparse import ArgumentParser
from hashlib import sha256
from pathlib import Path, PurePosixPath
import json
import stat
import zipfile

ROOT = Path(__file__).resolve().parent.parent  # tools/install_runtime.py -> lingguan/


def check_name(name):
    if not isinstance(name, str) or not name or '\\' in name or ':' in name:
        raise ValueError(f'Bad path: {name!r}')
    p = PurePosixPath(name)
    if p.is_absolute() or p.as_posix() != name or any(x in ('.', '..') for x in p.parts):
        raise ValueError(f'Bad path: {name!r}')
    if p.parts[0] not in ('art', 'Code'):
        raise ValueError(f'Outside runtime overlay: {name}')
    local = ROOT.joinpath(*p.parts)
    if any(x.is_symlink() for x in (local, *local.parents) if x != ROOT and x.is_relative_to(ROOT)):
        raise ValueError(f'Refuse symlink: {name}')
    return local


def read_lock():
    lock = json.loads((ROOT / 'runtime-owner-lock.json').read_text(encoding='utf-8'))
    if lock.get('schema') != 'lingguan-owner-overlay/1':
        raise ValueError('Unknown owner overlay receipt version')
    rows = lock['files']
    if not rows or len({r['path'].casefold() for r in rows}) != len(rows):
        raise ValueError('Empty or duplicate path in lock')
    return lock


def sha_file(path):
    with path.open('rb') as fp:
        return sha256(fp.read()).hexdigest()


def restore(source, lock):
    rows = {r['path']: r for r in lock['files']}
    targets = {n: check_name(n) for n in rows}
    if not source.is_file() or source.stat().st_size != lock['archive_bytes'] or sha_file(source) != lock['archive_sha256']:
        raise ValueError('Wrong owner ZIP. Refusing to install; no files changed.')
    with zipfile.ZipFile(source) as z:
        members = z.infolist()
        if len(members) != len(rows) or set(e.filename for e in members) != set(rows):
            raise ValueError('Owner ZIP contains missing or unexpected paths')
        fresh = {}
        for e in members:
            r = rows[e.filename]
            p = targets[e.filename]
            mode = stat.S_IFMT(e.external_attr >> 16)
            if e.is_dir() or mode not in (0, stat.S_IFREG) or e.file_size != r['bytes']:
                raise ValueError(f'Bad archive record: {e.filename}')
            payload = z.read(e)
            if sha256(payload).hexdigest() != r['sha256']:
                raise ValueError(f'Unexpected asset hash: {e.filename}')
            if p.exists():
                if not p.is_file() or sha_file(p) != r['sha256']:
                    raise ValueError(f'Refuse to overwrite a different local file: {e.filename}')
            else:
                if any(x.exists() and not x.is_dir() for x in p.parents if x.is_relative_to(ROOT)):
                    raise ValueError(f'Refuse non-directory parent: {e.filename}')
                fresh[p] = payload
        # All lock/hash/path/overwrite checks have completed before the first write.
        for p, payload in fresh.items():
            p.parent.mkdir(parents=True, exist_ok=True)
            with p.open('xb') as f:
                f.write(payload)
    return len(fresh)


def verify(lock):
    missing = []
    for r in lock['files']:
        p = check_name(r['path'])
        if not p.is_file() or p.stat().st_size != r['bytes'] or sha_file(p) != r['sha256']:
            missing.append(r['path'])
    if missing:
        raise ValueError('Missing or invalid owner assets:\n  ' + '\n  '.join(missing))


def main():
    cli = ArgumentParser(description=__doc__)
    cli.add_argument('owner_zip', type=Path, nargs='?')
    args = cli.parse_args()
    try:
        lock = read_lock()
        installed = restore(args.owner_zip.expanduser(), lock) if args.owner_zip else 0
        verify(lock)
        print(f"RUNTIME OVERLAY PASS: {len(lock['files'])} files verified, {installed} installed; base {lock['commit'][:7]}")
    except (OSError, ValueError, zipfile.BadZipFile, KeyError) as e:
        raise SystemExit(str(e))


if __name__ == '__main__':
    main()
