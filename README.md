# Tabanca Pin Out Rehberi

Tabanca markalarının pin şablonlarını ve makinelerin kablo/adres bağlantılarını Excel yerine tek bir HTML sayfasından yönetmek için.

## Kullanım 1 — Tabanca.exe (önerilen, Excel gibi)

`Fiam` klasöründeki dosyalar ağ paylaşımında (ör. `\\10.30.1.5\...\Tabanca`) yan yana durur:

```
Tabanca.exe            ← düzenleyen bunu açar
TABANCA_PIN.html       ← sadece bakanlar bunu da açabilir
Tabanca_Listesi.xlsx   ← her kayıtta kendiliğinden yazılır
src\                   ← veriler ve yedekler
```

1. `Tabanca.exe`'ye çift tıkla. Rehber kendi penceresinde açılır.
2. **🔒 Düzenle** → şifre. Yaptığın her değişiklik 1–2 saniye içinde `src` klasörüne yazılır; klasör seçmek, izin vermek ya da
   Kaydet'e basmak yoktur.
3. Masaüstüne koymak için: **⚙️ Ayarlar → 📌 Masaüstü kısayolu**. Logo programın içindedir.

Başka bilgisayarda da aynıdır: kısayolu açmak yeter, bir şey kurulmaz ve ayarlanmaz.

**Programı ilk kez koyarken:** dosya internetten indiği için Windows engelleyebilir. `Tabanca.exe`'ye sağ tık → *Özellikler* →
altta **Engellemeyi kaldır** → *Tamam* (bir kez).

### Program ne yapar, ne yapmaz?

- `TABANCA_PIN.html` sayfasını Edge penceresinde açar ve sayfanın yaptığı kayıtları yanındaki `src` klasörüne, kullanıcının kendi
  Windows izniyle yazar. Tarayıcı bir sayfanın ağ klasörüne kendiliğinden yazmasına izin vermediği için gereklidir.
- Sadece çalıştığı bilgisayardan erişilir (`127.0.0.1`), hiçbir yere bilgi göndermez, kurulmaz, yönetici izni istemez; pencere
  kapanınca kapanır.
- Kaynak kodu `program/Tabanca.cs`; `program/derle.bat` onu Windows'ta hazır gelen derleyiciyle derler. `program/test.js` denemeleri,
  GitHub'da gerçek Windows'ta, ağ klasöründen ve Edge ile çalışır (`.github/workflows/windows-deneme.yml`).
- Şirket dışarıdan program çalıştırmaya izin vermiyorsa program açılmaz; o zaman aşağıdaki yollardan biri kullanılır.

### Excel listesi

Her kayıttan sonra `Tabanca_Listesi.xlsx` yeniden yazılır: **Bağlantılar** (kablo renkleri boyalı), **Makineler**, **Köprüler**.
Excel bakmak, süzmek ve yazdırmak içindir; değişiklik programda yapılır. Dosya birinin ekranında açıksa kapatılınca güncellenir.

### HTML'i doğrudan açmak

`TABANCA_PIN.html`'e çift tıklayan aynı veriyi görür; başkası kaydedince sayfa yenilemeden güncellenir (30 saniyede bir bakar).
Buradan değişiklik yapılırsa **💾 Kaydet**'te `src` içindeki `veri.js` ve `tabanca_makine_veriler.json` dosyalarının bir kez seçilmesi,
Edge her açıldığında da bir kez izin verilmesi gerekir.

## Kullanım 2 — Web sunucusunda

Rehber bir web sunucusunda (IIS veya Apache + PHP) da çalışır; o zaman program da gerekmez. Kurulum adımları **[BILGI_ISLEM_KURULUM.md](BILGI_ISLEM_KURULUM.md)** dosyasında.

Sunucu hazır olunca `TABANCA_PIN.html` içindeki `const SUNUCU_ADRESI = "";` satırına adresi yaz
(ör. `"http://10.30.1.5/tabanca/TABANCA_PIN.html"`): klasör seçme tamamen kapanır, ağ paylaşımındaki eski sayfa ve kısayollar
kendiliğinden sunucuya yönlenir.

### Eski not — PHP'li bir hostingde

`Fiam` klasörünün içeriğini hostinge yükle, `src` klasörüne yazma izni ver, sayfayı adresinden aç. Kayıt `src/kaydet.php` üzerinden yapılır. Kaydetmeyi şifrelemek için `kaydet.php` içindeki `$EDIT_PASSWORD` değerini doldur.

## Makine listesi ve tabanca atama

- **🏭 Makine Listesi** sayfası fabrikadaki bütün makineleri tek tabloda gösterir: bölge, kod, ad, marka, tabanca, soket ve bağlantı durumu.
  Sütun başlığına tıklayınca sıralanır, bölge düğmeleriyle süzülür, **🖨️ Listeyi yazdır** ile çıktısı alınır. İstenirse kart görünümüne geçilir.
- Düzenleme modunda iki adım vardır:
  1. **➕ Makine ekle** — sadece bölge, kod ve ad girilir (bölge listeden seçilebilir).
  2. **🔫 Makineye tabanca ata** — ① bölge seçilir, ② o bölgenin makineleri listelenir ve makine seçilir (istenirse sadece tabancası olmayanlar),
     ③ marka ve tabanca kodu girilir. **Ata ve şemayı aç** deyince markanın uç listesi makineye gelir ve bağlantı şeması hemen açılır.
- Yeni makine eklerken marka da seçilirse makine eklenir, tabanca atanır ve bağlantı şeması tek adımda açılır.
- **📋 Başka makineye kopyala** (Bağlantı Şeması, düzenleme modu): tabancayı uçları, kablo renkleri, adresleri ve köprüleriyle seçilen makineye kopyalar.
  Makinede zaten tabanca varsa kopya 2. tabanca olarak eklenir ya da istenirse onun yerine konur. İstenirse adresler boş bırakılır.
- Tabancası olmayan makineler listede **🔫 Tabanca yok** olarak görünür ve filtrelenebilir.
- Fabrikadaki **290 makine** (`MAKINELER_2026.xlsx`) listeye yüklendi; Excel'deki "Kritik = EVET" olanlar **⚠️ Kritik** olarak görünür ve süzülebilir.
- **Yeni makine geldiğinde:** düzenleme modunda **➕ Makine ekle** ile tek tek, ya da **⬆️ Excel'den makine yükle** ile toplu eklenir.
  Excel/CSV'de *Makine Kodu, Makine Adı, Hat / Bölüm, Açıklama, Kritik* sütunları olmalı. Yeni kodlar eklenir, var olan kodların
  adı/bölgesi/açıklaması güncellenir; tabanca ve bağlantı bilgilerine dokunulmaz. Aynı dosya tekrar yüklenirse makine çoğalmaz.
- Excel okuyucu (SheetJS, Apache-2.0) `Fiam/src/lib/` içindedir, internet olmadan da çalışır.

## Bağlantı durumu

- Makinenin durumu artık uçların doluluğuna göre değil, **elle** belirlenir: **🔫 Tabanca yok → ⏳ Bekliyor → ✅ Bağlantı tamam**.
  Bağlantı sayfasında (düzenleme modu) **✅ Bağlantı tamam olarak işaretle** butonuyla işaretlenir, gerekirse geri alınır.
  Makine listesinde, ana sayfada ve filtrelerde bu durum kullanılır.

## Kayıt güvenliği

- **Yedekler:** `src/yedek/` klasöründe son 50 yedek tutulur. Program 10 dakikada en fazla bir yedek alır, makine ya da tabanca
  sayısı azalıyorsa her zaman alır; web sunucusunda her kayıtta alınır. Ayrıca **6 ayda bir** `src/yedek/6aylik/` klasörüne
  `donem_YYYY-AA-GG.json` adıyla **hiç silinmeyen kalıcı yedek** alınır. Son kalıcı yedeğin tarihi **⚙️ Ayarlar**'da görünür.
- **Yarım dosya kalmaz:** Program önce geçici dosyaya yazar, sonra yer değiştirir ve okuyup kontrol eder.
- **Aynı anda iki kişi** kaydederse ikincisine sorulur; veri sessizce ezilmez.
- **Program kapanır ya da ağ koparsa** değişiklik o bilgisayarda bekler, bağlantı gelince kendiliğinden kaydedilir.
- `veri.js` ile JSON dosyasından biri eski kalmışsa program en son kaydedileni açar.
- HTML doğrudan açıldığında klasördeki veri gösterilir. Tarayıcıda daha yeni, kaydedilmiş bir kopya varsa silinmez;
  **⚙️ Ayarlar → ♻️ Geri getir** ile açılabilir.
- "Kaydedilmemiş değişiklikler var" sorusunda İPTAL denirse değişiklikler silinmez; **⚙️ Ayarlar → ♻️ Geri getir** ile geri yüklenir.

## Köprüler

- Bağlantı sayfasında (düzenleme modu) **🔗 Köprüler** bölümünden iki uç arasına köprü eklenir; rengi listeden seçilir.
  Köprü şemada kendi renginde kavisli bir kablo olarak çizilir, uç bilgi kartında ve uç listesinde "🔗 Köprülü" olarak görünür.
- Markaya varsayılan köprü tanımlanabilir (**🏷️ Markalar → 🔗 varsayılan köprüler**); o markayla tabanca atanınca makineye kendiliğinden gelir.
  Desoutter için INPUT 0VE ↔ OUTPUT 0VE (mavi) hazır gelir.

## Sinyal seçenekleri (elle yazma sadece adreste)

- Makine sayfasında **sadece adres elle yazılır**. Sinyal (isim + açıklama) ve kablo rengi listeden seçilir.
- Seçenekler markaya göredir ve **🏷️ Markalar → 📚 Sinyal seçenekleri** bölümünde düzenlenir (düzenleme modunda).
  Varsayılan olarak markanın uç listesinden gelir; Kilews için kılavuzdaki olaylar (OK, NG, NG-High, Start IN, Confirm…) da hazırdır.
- **Grup** alanı, seçeneğin hangi uçlarda çıkacağını belirler (ör. ÇIKIŞ seçenekleri sadece çıkış uçlarında). Boş bırakılırsa her uçta çıkar.
- Marka uç listesine yeni sinyal yazıldığında seçeneklere de kendiliğinden eklenir.
- Bağlantı sayfasındaki **📚 Yeni sinyal seçeneği ekle** ile renk ekler gibi doğrudan seçenek eklenebilir (örn. FIAM pin 1 için "Run — Çalıştır").

## Şifre

- **Bakmak için şifre gerekmez.** Değiştirmek için sağ üstteki **🔒 Düzenle** butonuna basıp şifre girilir.
- İlk şifre **1234** — ilk iş **⚙️ Ayarlar → Şifreyi değiştir** bölümünden değiştir.
- 20 dakika işlem yapılmazsa düzenleme kendiliğinden kilitlenir.
- Şifre veride düz metin olarak değil, SHA-256 (tuz + şifre) olarak `settings` altında tutulur.
  Sunucu modunda `kaydet.php` her kayıtta şifreyi kendisi kontrol eder. Bilgisayarda (çift tıklayınca) şifre sadece
  sayfayı korur; JSON dosyasını elle açan biri yine de değiştirebilir.
- Şifreyi unutursan: `src/tabanca_makine_veriler.json` içindeki `"settings"` bölümünü silersen şifre tekrar **1234** olur.

## Varsayılan marka tanımları

| Marka | Soket | Kaynak |
|---|---|---|
| Desoutter | 2 klemens bloğu (INPUT 13, OUTPUT 13), dikey | Kılavuz sayfası (VALSP'li) |
| FIAM | DB25 | TPU-C3 rehberi |
| Doğa, Sehan | DB25 | HDC serisi 25P I/O, P64 = 1 (PLC) |
| Kilews | 2 klemens bloğu (OUTPUT 20, INPUT 20), yatay | KL-GTCS kullanım kılavuzu (s. 32–33, 47): OUT1–9 ve IN_1–10, 40 klemensin tamamı |

Hepsi **Markalar & Şablonlar** sayfasından değiştirilebilir, pin eklenip silinebilir.

## Soket şeması ve görseller

- **Markalar & Şablonlar** sayfasında her markaya soket tipi seçilir: D-Sub 9/15/25/37, klemens sırası veya dairesel (şematik).
  Seçilen tipe göre **Pin & Bağlantı** sayfasında soketin çizimi otomatik oluşur.
- Bütün soketler sadece **arka (kablo / lehim) tarafından** çizilir; PDF ve yazdırmada da yalnız arka görünüm çıkar.
- **Klemens blokları** (Desoutter, Kilews gibi): markaya istediğin kadar blok tanımlanır (örn. `INPUT`, `OUTPUT`),
  her bloğa klemens etiketleri sırayla yazılır (`GND, +24V, 0VE, STOP, n.c., 1-8`), yerleşim dikey veya yatay seçilir.
  Şemada her klemensin yanında İngilizce sinyal adı ve Türkçe açıklaması görünür. Pin tablosundaki **Blok** sütunu pinin hangi bloğa ait olduğunu belirler.
- Pinler, tablodaki **kablo rengine** göre renklenir: tek renk, yan yana çift renk veya siyah kablo + numara. Boş pinler gri kalır.
  Şemadaki bir pine tıklayınca tablodaki satırı gösterilir; tablodaki satıra girince de şemada işaretlenir.
- Her makinenin soket gövde rengi ayrı seçilebilir. Pin tablosunun üstündeki alandan yeni kablo rengi eklenebilir.
- Her markaya ve makineye **görsel** (kılavuzdaki soket çizimi, sahadan fotoğraf) yüklenebilir.
  Görsel küçültülüp `src/gorseller/` klasörüne kaydedilir. Makinenin kendi görseli yoksa markanın görseli gösterilir.
- **Veri / Yedek → JSON yedeği yükle** ile eski "FIAM TPU-C3 DB25 Bağlantı Rehberi" dosyası (`fiam_db25_veriler.json`)
  içe aktarılabilir; içindeki makineler FIAM markasıyla mevcut listeye eklenir.

## Dosyalar

| Dosya | Açıklama |
|---|---|
| `Fiam/TABANCA_PIN.html` | Uygulamanın kendisi |
| `Fiam/Tabanca.exe` | Sayfayı açan ve değişiklikleri `src` klasörüne yazan program (kaynağı `program/Tabanca.cs`) |
| `Fiam/logo.ico`, `Fiam/logo.svg` | Uygulama logosu |
| `Fiam/src/tabanca_makine_veriler.json` | Asıl veri |
| `Fiam/src/veri.js` | Verinin kopyası; sayfa çift tıklayınca bunu okur (otomatik güncellenir, elle düzenleme) |
| `Fiam/src/kaydet.php` | Sunucu modunda kaydetme ucu |
| `Fiam/src/yedek/` | Otomatik yedekler (son 50) |
| `Fiam/src/gorseller/` | Yüklenen soket görselleri |
