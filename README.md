# Yandex Games Block (Windows)

Windows kompyuterda **faqat Yandex O'yinlar** (`yandex.com/games`, `yandex.ru/games`, `yandex.uz/games` va h.k.) sahifalarini barcha brauzerlarda bloklaydigan dastur. Yandex'ning qolgan qismi (qidiruv, pochta, xarita) odatdagidek ishlaydi.

## Imkoniyatlar

- O'rnatilganda parol avtomatik **`hechkim`** bo'ladi va bloklash darhol yoqiladi.
- Bloklashni faqat parol bilan o'chirish mumkin (5 marta noto'g'ri kiritilsa, 30 soniya kutiladi).
- **+5 daqiqa** tugmasi: parolsiz, kuniga 4 marta, har kuni yangilanadi.
- Fon xizmati (SYSTEM) kompyuter qayta yonganda ham ishlaydi; dasturni bloklash yoqiq turganda o'chirib tashlab bo'lmaydi.
- Chrome, Edge, Brave, Yandex Browser, Chromium: brauzer siyosati (`URLBlocklist`) orqali.
- Firefox: `WebsiteFilter` siyosati orqali. Firefox siyosatni faqat ishga tushganda o'qigani uchun unda **+5 daqiqa ishlamaydi** (doim bloklangan).
- **Yordamchi** (`--agent`): har bir foydalanuvchi kirganda ko'rinmas holda ishga tushadi. "+5 daqiqa" tugaganda ochiq qolgan o'yin varag'ini (sarlavhasida "Яндекс Игры" / "Yandex Games" bo'lgan) o'zi yopadi.

## O'rnatish

1. Actions → oxirgi "EXE yig'ish" → `YandexBlock-exe` artefaktini yuklab oling.
2. `YandexBlock.exe` ni oching → **O'rnatish** (administrator ruxsati so'raladi).
3. Brauzerlarni qayta oching.

## Cheklovlar

- Kompyuterda administrator huquqi bor odam xizmatni majburan to'xtata oladi. Bolalar uchun oddiy (standart) Windows hisobi tavsiya etiladi.
- Bloklash domen+yo'l bo'yicha ishlaydi; o'yinlarning boshqa saytlardagi nusxalari bloklanmaydi.

## Ishlab chiqish

```bash
dotnet run --project tests/CoreTests
dotnet build src/YandexBlock -c Release
```
