import hashlib
import hmac

DIGEST = 'facd11447092e6518c0a517fb1a31c4e17f867fa3a722b844ea3115a55442d67'


def check(value):
    return hmac.compare_digest(hashlib.sha256(value.encode()).hexdigest(), DIGEST)


if __name__ == '__main__':
    print('Доступ дозволено' if check(input('Введіть пароль: ')) else 'Доступ заборонено')
