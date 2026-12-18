def check(value):
    return value == '2026_IPZ-23-1_Yampol_Vladyslav_variant:20_'


if __name__ == '__main__':
    print('Доступ дозволено' if check(input('Введіть пароль: ')) else 'Доступ заборонено')
