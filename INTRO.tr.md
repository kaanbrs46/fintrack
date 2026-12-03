# FinTrack

FinTrack, gelir ve giderlerini kaydetmek ve aylık harcamalarını takip etmek isteyenler için yerel bir kişisel finans uygulamasıdır. İşlemler Türk lirası (TRY) cinsinden tutulur.

## Neler yapabilirsin?

- Gelir ve gider kayıtları ekleyebilir, düzenleyebilir ve silebilirsin.
- Seçtiğin ayın toplam gelirini, giderini ve bakiyesini görebilirsin.
- Aylık harcama limiti belirleyip kalan bütçeyi ve kategori bazında giderleri izleyebilirsin.

## Nasıl çalışır?

React arayüzü, ASP.NET Core API üzerinden PostgreSQL’e bağlanır. Para tutarları kuruş cinsinden tam sayı olarak saklanır. İşlemler ve bütçeler oturum açan hesaba göre ayrılır. Uygulama Docker Compose ile yerelde çalıştırılabilir.

Kurulum ve test adımları için [README](README.md) dosyasına bak.
