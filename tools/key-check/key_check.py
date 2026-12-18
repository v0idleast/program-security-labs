"""Compare separate program implementations using variant 20 inputs."""
import subprocess
import sys
from pathlib import Path

KEY = '2026_IPZ-23-1_Yampol_Vladyslav_variant:20_'
HERE = Path(__file__).parent


def verdict(program, value):
    result = subprocess.run([sys.executable, '-B', str(HERE / program)], input=value + '\n',
                            capture_output=True, text=True, check=True)
    return result.stdout.endswith('Доступ дозволено\n')


if __name__ == '__main__':
    print('Input | literal | SHA-256 | encoded SHA-256')
    for label, value in [('Key #1', KEY), ('wrong variant', KEY.replace(':20_', ':21_')), ('empty', ''),
                         ('trailing space', KEY + ' '), ('Unicode', 'пароль')]:
        results = [verdict(program, value) for program in ('original.py', 'hashed.py', 'encoded.py')]
        assert results == [value == KEY] * 3
        print(label, *results, sep=' | ')
    print('All five comparison cases agree.')
