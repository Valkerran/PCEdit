"""Start a published PCEdit and check it is still running after a while (issue #182).

Usage: smoke_start.py <executable> [seconds]

A Native AOT build that cannot start - app-local ICU not found, a native library missing, a type
initializer that needs reflection - dies within a second, before any window appears. One that is
still running after the wait has got past all of that; the check then closes it. The settings,
backups and log go to a throwaway home folder on Linux and macOS (Windows runners are throwaway).
"""
import os
import subprocess
import sys
import tempfile


def stays_running(command, seconds=10, env=None):
    process = subprocess.Popen(command, env=env)
    try:
        process.wait(timeout=seconds)
    except subprocess.TimeoutExpired:
        process.kill()
        process.wait()
        return True
    print(f'!! {command[0]} exited with code {process.returncode} after less than {seconds} s', file=sys.stderr)
    return False


def main(argv):
    if len(argv) not in (2, 3):
        print(__doc__, file=sys.stderr)
        return 2
    seconds = int(argv[2]) if len(argv) == 3 else 10
    with tempfile.TemporaryDirectory() as home:
        env = dict(os.environ, HOME=home, XDG_CONFIG_HOME=os.path.join(home, '.config'),
                   XDG_DATA_HOME=os.path.join(home, '.local', 'share'))
        if not stays_running([os.path.abspath(argv[1])], seconds, env):
            return 1
    print(f'>> {argv[1]} started and was still running after {seconds} s')
    return 0


if __name__ == '__main__':
    sys.exit(main(sys.argv))
