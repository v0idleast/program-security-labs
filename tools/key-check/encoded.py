"""Educational comparison using an alternate representation of its constant."""
import base64
import hashlib
import hmac

_PARTS = ('+s0RRHCS5lGM', 'ClF/saMcThf4', 'Z/o6ciuETqMRWlVELWc=')


def check(value):
    expected = base64.b64decode(''.join(_PARTS))
    actual = hashlib.sha256(value.encode()).digest()
    return hmac.compare_digest(actual, expected)


if __name__ == '__main__':
    print('Доступ дозволено' if check(input('Введіть пароль: ')) else 'Доступ заборонено')
