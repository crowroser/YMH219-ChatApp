# YMH219 - Sohbet Uygulaması

Aynı çözümde bir Windows Forms sunucusu ve bir Windows Forms istemcisi. Sunucu aynı anda tek istemci kabul eder; istemci kullanıcı adıyla bağlanır ve iki taraf birbirine satır tabanlı mesaj gönderir.

## 1. Proje adı ve kısa açıklama

**YMH219-ChatApp**, Nesne Tabanlı Programlama dersi için hazırlanmış yerel ağ sohbet uygulamasıdır. Çözüm üç projeden oluşur:

- `Chat.Protocol`: paylaşılan ileti tipi, satır protokolü, doğrulama ve hata metinleri
- `ChatServer`: TCP dinleyicisi, tek istemci oturumu ve sunucu formu
- `ChatClient`: TCP istemci oturumu ve istemci formu

Sunucu ve istemci aynı satır biçimini kullanır; protokol kodu iki projede kopyalanmaz.

## 2. Kullanılan teknoloji ve NuGet paketleri

- .NET 8
- Windows Forms (`net8.0-windows`)
- `TcpListener` / `TcpClient`
- `StreamReader` / `StreamWriter` (UTF-8, satır tabanlı)
- `async/await` ve `Control.Invoke` / `BeginInvoke`
- Harici NuGet paketi kullanılmamıştır.

## 3. Kurulum ve çalıştırma

Gereksinimler: Windows 10/11 ve .NET 8 SDK.

```powershell
git clone <depo-adresi>
cd YMH219-ChatApp
dotnet build
```

İki ayrı terminalde:

```powershell
dotnet run --project ChatServer
dotnet run --project ChatClient
```

Visual Studio 2022 ile `YMH219-ChatApp.sln` açılır. Sunucu ve istemci projeleri birlikte çalıştırılabilir (çözüm özelliklerinde **Birden çok başlangıç projesi**).

Varsayılan uç: `127.0.0.1:5050`.

1. Sunucuda portu kontrol edip **Başlat** düğmesine basın.
2. İstemcide IP, port ve kullanıcı adını girip **Bağlan** düğmesine basın.
3. Mesajı yazıp **Gönder** düğmesine veya Enter'a basın.
4. Sunucudaki **İstemciye Gönder** alanıyla istemciye sistem duyurusu gönderilebilir.
5. **Bağlantıyı Kes** istemciyi ayırır; sunucu yeni bağlantıya hazır kalır.

## 4. Temel özellikler

- Sunucu dinlemeye başlar, durdurulabilir ve portu metin kutusundan değiştirilebilir.
- Sunucu aynı anda yalnızca bir istemci kabul eder. İkinci istemciye `SYS|Sunucu dolu...` yazılır ve soket kapatılır; birinci sohbet devam eder.
- İstemci kullanıcı adı, IP ve port ile bağlanır; mesaj gönderir, bağlantıyı keser.
- Gönderilen ve alınan iletiler zaman damgasıyla listede görünür.
- Sunucu, bağlı istemcinin adını, uç noktasını ve bağlanma zamanını gösterir.
- İstemci ayrılınca sunucu bilgi alanı temizlenir.
- Sunucu kapalı, port dolu veya bağlantı koparsa istemci kapanmaz; Türkçe hata metni gösterir.
- Boş kullanıcı adı, boş mesaj ve geçersiz port gönderilmez.
- Arayüz güncellemeleri oturum iş parçacığından `BeginInvoke` ile yapılır; liste kontrolüne başka iş parçacığından doğrudan erişilmez.

### Satır protokolü

Her ileti tek satırdır. Alan ayırıcı `|` karakteridir. Metin içindeki `|`, `\`, `\r` ve `\n` gönderen tarafta kaçırılır.

| Tür | Biçim | Yön |
| --- | --- | --- |
| Katıl | `JOIN\|kullanıcı` | istemci → sunucu |
| Mesaj | `MSG\|kullanıcı\|utc-zaman\|metin` | istemci → sunucu |
| Sistem | `SYS\|metin` | sunucu → istemci |
| Ayrıl | `LEAVE\|kullanıcı` | istemci → sunucu |
| Ret | `SYS\|Sunucu dolu...` | sunucu → ikinci istemci |

`ChatLineCodec` kodlama/çözme ve kaçış karakterlerini yönetir. `ChatValidation` port, kullanıcı adı ve mesaj sınırlarını doğrular. `ChatErrorText` beklenen bağlantı hatalarını Türkçe metne çevirir.

## 5. Ekran görüntüleri

Sunucu:

![Sohbet sunucusu](docs/chat-server.png)

İstemci:

![Sohbet istemcisi](docs/chat-client.png)

## 6. Bilinen sınırlamalar ve geliştirme notları

- Bu ödev üretim sohbeti değildir. Kimlik doğrulama, şifreleme ve internet üzerinden eşleşme yoktur.
- Sunucu aynı anda tek istemci kabul eder; çoklu oda ve özel mesaj isteğe bağlı geliştirmelerdir.
- Sunucudan istemciye gönderilen metinler sistem duyurusudur (`SYS`); ayrı bir kullanıcı hesabı yoktur.
- Mesaj geçmişi dosyaya yazılmaz; pencere kapanınca liste kaybolur.
- Yerel ağda bağlantı denerken Windows güvenlik duvarı izin penceresi açabilir. Önce `127.0.0.1` ile deneyin.
- Sunucu `IPAddress.Any` üzerinde dinler; aynı makinede ve yerel ağda erişilebilir.
- Ekran görüntüleri `--capture docs` parametresiyle üretilmiştir; örnek mesajlar yalnızca görüntü içindir.

## 7. Ad-soyad ve öğrenci numarası

**Muhammed Fatih Gülcü** — **220541125**
