# Attention

Telegram akkauntingizda **sizni mention qilishganda** yoki **xabaringizga reply yozishganda** ekranning o'ng pastki burchagida majburiy (force) bildirishnoma chiqaradigan Windows tray ilovasi.

- C# / .NET 9, WinForms (qorong'i, gradientli zamonaviy UI)
- [WTelegramClient](https://github.com/wiz0u/WTelegramClient) orqali to'g'ridan-to'g'ri MTProto sessiya (bot emas — sizning shaxsiy akkauntingiz)
- Tray'da ishlaydi, Windows bilan birga avtomatik ishga tushadi

## Imkoniyatlar

| | |
|---|---|
| Mention aniqlash | `@username`, ism orqali belgilash (`MessageEntityMentionName`) va Telegram'ning `mentioned` bayrog'i |
| Reply aniqlash | Xabar sizning xabaringizga javob ekani tekshiriladi (kesh + kerak bo'lsa `messages.getMessages`) |
| Barcha chat turlari | Shaxsiy chatlar, guruhlar, superguruhlar, forum topic'lar |
| Karta | Fokusni o'g'irlamaydi, doim ustda, silliq animatsiya, taymer, sichqoncha ustida pauza |
| Majburiy rejim | Karta siz yopmaguningizcha ekranda qoladi |
| Bosish | Chap tugma — xabarni Telegram Desktop'da ochadi; o'ng tugma / ✕ — yopadi |
| Ishonchlilik | Avtomatik qayta ulanish (exponential backoff), uyqu/tarmoq o'zgarishidan keyin tiklanish, offline paytda o'tkazib yuborilgan update'larni yetkazish (12 soatgacha) |
| Xavfsizlik | API Hash Windows DPAPI bilan shifrlangan; sessiya fayli WTelegramClient tomonidan shifrlanadi |
| Boshqalar | Tarix (300 ta), bugungi statistika, bezovta qilmaslik rejimi, bitta nusxa (single instance), log fayllar |

## O'rnatish

### 1. API kalitlarini olish
1. <https://my.telegram.org> saytiga kiring → **API development tools**
2. Ilova yarating va **api_id** hamda **api_hash** ni nusxalang

### 2. Build va ishga tushirish
```powershell
dotnet run --project src/Attention
```

Tayyor `.exe` (bitta fayl) yasash:
```powershell
dotnet publish src/Attention -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```
> `--self-contained true` qilsangiz, kompyuterda .NET o'rnatilmagan bo'lsa ham ishlaydi (fayl hajmi kattaroq).

### 3. Birinchi kirish
1. Oynada **API ID**, **API Hash** va **telefon raqam**ni kiriting → **Ulanish**
2. Telegram ilovangizga kelgan **kodni** kiriting
3. Agar 2FA yoqilgan bo'lsa — **bulutli parolni** kiriting

Shundan keyin oynani yopishingiz mumkin — ilova tray'da ishlashda davom etadi. Keyingi safar sessiya avtomatik tiklanadi.

## Ma'lumotlar joylashuvi

`%AppData%\Attention\`

| Fayl | Tavsif |
|---|---|
| `settings.json` | Sozlamalar (API Hash shifrlangan) |
| `telegram.session` | Telegram sessiyasi — **hech kimga bermang** |
| `updates.state` | Update holati (offline xabarlarni olish uchun) |
| `history.json` | Bildirishnomalar tarixi |
| `logs/` | Kunlik loglar (7 kun saqlanadi) |

Autostart: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Attention` (admin huquqi kerak emas).

## Loyiha tuzilmasi

```
src/Attention/
├── Program.cs                 # Kirish nuqtasi, single-instance, global xato ushlash
├── TrayContext.cs             # Tray ikonka, menyu, barcha qismlarni bog'lash
├── Core/
│   ├── Infrastructure.cs      # Sozlamalar, log, autostart, tarix, model
│   └── TelegramService.cs     # Sessiya, login, update tahlili, qayta ulanish
└── UI/
    ├── Theme.cs               # Ranglar, shriftlar, DWM, runtime ikonkalar
    ├── Controls.cs            # Maxsus kontrollar (tugma, toggle, stepper, ...)
    ├── MainForm.cs            # Hisob / Sozlamalar / Tarix sahifalari
    ├── InputDialog.cs         # Kod va parol kiritish
    └── NotificationCard.cs    # Bildirishnoma kartasi va menejeri
```

## Eslatma

Bu ilova shaxsiy akkauntingiz bilan userbot sifatida ishlaydi va faqat update'larni **o'qiydi** (hech narsa yubormaydi). Shunga qaramay, Telegram'ning [API foydalanish shartlariga](https://core.telegram.org/api/terms) rioya qiling.
