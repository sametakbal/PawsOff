# PawsOff

[English](README.md)

Ofisteki şakacıları Windows bilgisayarından uzak tutar. PawsOff bütün ekranları kaplar, şifreni yazana kadar klavye ve fareyi engeller, girmeye çalışanın fotoğrafını çeker.

![Yanlış şifreden sonra PawsOff kilit ekranı](docs/lock-screen.png)

- Tek C# dosyası, bağımlılığı yok
- Windows'la gelen derleyiciyle derlenir: SDK ve kurulum gerekmez
- Yönetici yetkisi olmadan çalışır
- İndirme, derleme gibi çalışan işler devam eder, bilgisayar kendiliğinden uykuya geçmez
- Arayüzü Türkçe ve İngilizce

## Başlangıç

Windows 10 veya 11 gerekir.

1. Bu repoyu indir veya klonla.
2. `build.bat` dosyasına çift tıkla. `PawsOff.exe` oluşur.
3. `PawsOff.exe /camera` ile kameranın çalıştığını kontrol et.
4. İşlerini kaydet ve `PawsOff.exe` dosyasını aç. İlk açılışta şifre belirlersin, ardından ekran kilitlenir.

| Komut | Ne yapar |
|---|---|
| `PawsOff.exe` | Bilgisayarı kilitler |
| `PawsOff.exe /camera` | Test fotoğrafı çeker |
| `PawsOff.exe /password` | Şifreyi değiştirir |

Tuş kombinasyonuyla kilitlemek için `PawsOff.exe` dosyasına masaüstü kısayolu oluştur, özelliklerindeki **Kısayol tuşu** alanına örneğin Ctrl+Alt+K ata.

## Ne zaman fotoğraf çeker

- Yanlış şifre girilince
- Biri tuşa basıp veya tıklayıp 8 saniye içinde doğru şifreyi girmeyince
- Ctrl+Alt+Del'e basılınca

Fotoğraflar ve kayıt dosyası (`attempts.txt`) `Resimler\PawsOff` klasörüne kaydedilir. Her beşinci yanlış şifreden sonra 30 saniye beklenir. Süreleri `src/PawsOff.cs` başındaki `Settings` içinden değiştirebilirsin.

## Şifreni unutursan

Ctrl+Alt+Del'e bas. Windows kilitlenir; Windows parolanla oturum açınca PawsOff kapanır. Sonra `PawsOff.exe /password` komutunu çalıştır.

## Sınırlar

PawsOff şakacıları caydırır, gerçek bir güvenlik önlemi değildir. Hassas verileri korumak için Win+L kullan.

- Hiçbir program Ctrl+Alt+Del'i engelleyemez. PawsOff buna Windows'u kilitleyerek karşılık verir, böylece Görev Yöneticisi Windows parolanın arkasında kalır. Bunun için hesabında parola veya PIN olmalı. Kilitleme, politika ile kapatılmışsa çalışmaz.
- Biri yine de oturumu kapatabilir, yeniden başlatabilir veya güç düğmesine basabilir. Karşısına Windows giriş ekranı çıkar, ama kaydedilmemiş işler kaybolabilir.
- Kapağı kapatmak bilgisayarı yine uyutabilir, pille çalışan dizüstüler de uyuyabilir. Klavye veya fareyi taklit eden betikler de engellenir.
- PawsOff imzasız olduğu, klavyeyi yakaladığı ve kamerayı kullandığı için antivirüs uyarı verebilir. İş bilgisayarında önce IT birimine sor.

## Gizlilik

Fotoğraflar bilgisayarında kalır, PawsOff ağa bağlanmaz. Şifre yalnızca tuzlanmış PBKDF2 özeti olarak `%LOCALAPPDATA%\PawsOff` içinde saklanır.

Kilit ekranında kameranın fotoğraf çektiği yazar. Bu uyarıyı kaldırma: insanların fotoğrafları KVKK ve GDPR gibi yasalara göre kişisel veri sayılabilir.

## Katkı

Issue ve pull request'lere açığız. Windows'la gelen derleyici daha yenisini desteklemediği için kod C# 5 uyumlu kalmalı.

## Lisans

[MIT](LICENSE)
