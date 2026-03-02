# 🛒 E-Ticaret Microservices

**.NET 9 · RabbitMQ · PostgreSQL · Docker Compose**

---
## 🚀 Projeyi Ayağa Kaldır

### Tüm servisleri başlat
```bash
docker-compose up --build
```

### Servis URL'leri
| Servis | URL | Swagger |
|--------|-----|---------|
| Order Service | http://localhost:5001 | http://localhost:5001/swagger |
| Stock Service | http://localhost:5002 | http://localhost:5002/swagger |
| Notification Service | http://localhost:5003 | http://localhost:5003/swagger |
| RabbitMQ Management | http://localhost:15673 | admin / secret123 |

---

### Stok kontrol
```bash
curl http://localhost:5002/api/products
```

### Bildirim logları
```bash
curl http://localhost:5003/api/notifications
```
---

## 📨 RabbitMQ Exchange Yapısı

```
order.exchange (Direct)
├── routing key: order.stock    → stock.queue        → StockService
└── routing key: order.notify  → notification.queue → NotificationService

dlx.exchange (Dead Letter)
├── stock.dlq       (başarısız stok mesajları)
└── notification.dlq (başarısız bildirim mesajları)
```

---

## ⚙️ Özellikler

- ✅ **Microservices** — 3 bağımsız servis, her biri kendi veritabanıyla
- ✅ **RabbitMQ Direct Exchange** — Asenkron mesajlaşma
- ✅ **Dead Letter Queue (DLQ)** — Başarısız mesajlar için
- ✅ **Idempotency** — Tekrar işleme koruması (OrderId bazlı)
- ✅ **Repository Pattern** — Veri erişim soyutlaması
- ✅ **EF Core** — Code-first + otomatik migration
- ✅ **FluentValidation** — Request doğrulama
- ✅ **Serilog** — Yapılandırılmış loglama (console + dosya)
- ✅ **Polly Retry** — Exponential backoff (bildirim gönderimi)
- ✅ **Swagger/OpenAPI** — API dokümantasyonu
- ✅ **Docker Compose** — Tek komutla tüm altyapı
- ✅ **Health Endpoints** — /health endpoint her serviste

---

## 📧 E-posta Konfigürasyonu

`NotificationService/appsettings.json` dosyasında SMTP bilgilerini doldurun:

```json
"Email": {
  "SmtpHost": "smtp.gmail.com",
  "SmtpPort": 587,
  "FromAddress": "sizin@gmail.com",
  "FromName": "E-Ticaret Platform",
  "Username": "sizin@gmail.com",
  "Password": "uygulama-sifresi"
}
```

> SMTP bilgisi boş bırakılırsa e-posta simüle edilir (log'a yazılır).
