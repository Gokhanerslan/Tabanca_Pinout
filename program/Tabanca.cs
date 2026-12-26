/*
 * Tabanca Bağlantı Rehberi — masaüstü programı (Tabanca.exe)
 *
 * Ne yapar?
 *   - Kendi klasöründeki TABANCA_PIN.html sayfasını Edge penceresinde açar.
 *   - Sayfada yapılan her değişikliği yanındaki src klasörüne yazar.
 *     Excel gibi, dosyaya kullanıcının kendi Windows izniyle yazar; tarayıcı izni gerekmez.
 *   - Kayıttan sonra aynı klasöre Tabanca_Listesi.xlsx dosyasını yazar.
 *
 * Ne yapmaz?
 *   - Ağa açılmaz: sadece çalıştığı bilgisayarın kendisi bağlanabilir (127.0.0.1).
 *   - Hiçbir yere bilgi göndermez, bilgisayara kurulmaz, yönetici izni istemez.
 *   - Arkada kalmaz: pencere kapatılınca kendisi de kapanır.
 *
 * Sayfa ile konuşma şekli src/kaydet.php ile aynıdır; sayfa ikisiyle de değişmeden çalışır.
 * Derleme: program\derle.bat (Windows'ta hazır gelen derleyiciyi kullanır, bu yüzden C# 5 ile yazıldı).
 */
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

[assembly: AssemblyTitle("Tabanca Bağlantı Rehberi")]
[assembly: AssemblyDescription("Tabanca Bağlantı Rehberi sayfasını açar, değişiklikleri yanındaki src klasörüne kaydeder")]
[assembly: AssemblyProduct("Tabanca Bağlantı Rehberi")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace TabancaRehberi
{
    using Nesne = System.Collections.Generic.Dictionary<string, object>;

    /* ================== PROGRAM ================== */
    static class Program
    {
        const string SURUM = "1.0";
        const string SAYFA = "TABANCA_PIN.html";
        const int PORT_BAS = 47000, PORT_ARALIK = 2000, PORT_DENE = 20;
        static int kapanmaSn = 20;        // son pencere kapandıktan sonra bu kadar bekleyip kapan (sayfa yenilenmiş olabilir)
        const int ACILMA_SN = 180;        // sayfa hiç açılmazsa bu kadar sonra kapan
        const int HABERSIZ_SN = 4 * 3600; // bağlantı haber vermeden kesildiyse (Edge sayfayı uyutmuş olabilir) hemen kapanma

        static string kok;                // programın bulunduğu klasör
        static string kimlik;             // aynı klasör + aynı kullanıcı: program zaten açıksa tanımak için
        static int port;
        static Depo depo;
        static int acikPencere;           // açık sayfa penceresi sayısı
        static int acilan, kapanan;       // toplam açılan / kapandığını bildiren pencere
        static int islemde;               // o anda cevaplanan istek sayısı

        [STAThread]
        static int Main(string[] args)
        {
            try { return Calistir(args); }
            catch (Exception e)
            {
                Mesaj("Beklenmeyen bir hata oluştu.\n\n" + e.GetType().Name + ": " + e.Message + "\n\nBu pencerenin ekran görüntüsünü gönder.");
                return 1;
            }
        }

        static int Calistir(string[] args)
        {
            bool pencere = true;
            string klasor = AppDomain.CurrentDomain.BaseDirectory;
            foreach (string a in args)    // sadece deneme (test) için
            {
                if (a == "--pencere-yok") pencere = false;
                else if (a.StartsWith("--klasor=")) klasor = a.Substring(9);
                else if (a.StartsWith("--kapanma=")) kapanmaSn = int.Parse(a.Substring(10));
            }
            kok = Path.GetFullPath(klasor);
            if (!kok.EndsWith(Path.DirectorySeparatorChar.ToString())) kok += Path.DirectorySeparatorChar;

            depo = new Depo(kok);
            if (!File.Exists(kok + SAYFA) || !depo.VeriVar)
            {
                Mesaj("Bu klasörde rehberin " + (File.Exists(kok + SAYFA) ? "verileri" : "sayfası") + " bulunamadı:\n" + kok +
                      "\n\nTabanca.exe, " + SAYFA + " dosyasının ve src klasörünün yanında durmalı. Masaüstüne programın kendisini değil, kısayolunu koy.");
                return 2;
            }

            kimlik = Araclar.Sha256(kok.ToLowerInvariant() + "|" + Environment.UserDomainName + "|" + Environment.UserName);
            // Her klasörün (ve kullanıcının) kapı numarası hep aynıdır: tarayıcıda bekleyen değişiklik kaybolmaz,
            // masaüstündeki deneme kopyası ile sunucudaki asıl veri birbirine karışmaz.
            int ilk = PORT_BAS + (int)(Convert.ToUInt32(kimlik.Substring(0, 8), 16) % PORT_ARALIK);
            TcpListener dinleyici = null;
            for (int p = ilk; p < ilk + PORT_DENE && dinleyici == null; p++)
            {
                dinleyici = Dinle(p); port = p;
                if (dinleyici == null && ZatenAcik(p)) { if (pencere) TarayiciAc(p); return 0; }   // program zaten açık: sadece pencere aç
            }                                                           // numarayı başka bir program kullanıyorsa sıradakini dene
            if (dinleyici == null) { Mesaj("Program başlatılamadı: bu bilgisayarda " + ilk + "–" + (ilk + PORT_DENE - 1) + " arası bağlantı numaralarının hepsi kullanımda.\n\nBu pencerenin ekran görüntüsünü gönder."); return 3; }

            Thread kabul = new Thread(delegate()
            {
                while (true)
                {
                    TcpClient c;
                    try { c = dinleyici.AcceptTcpClient(); } catch (SocketException) { return; } catch (ObjectDisposedException) { return; } catch (InvalidOperationException) { return; }
                    Thread t = new Thread(Baglanti); t.IsBackground = true; t.Start(c);
                }
            });
            kabul.IsBackground = true; kabul.Start();
            depo.Excel.Basla();
            if (pencere) TarayiciAc(port);

            // pencere kapanınca program da kapanır
            int bosta = 0, onceki = Environment.TickCount;
            while (true)
            {
                Thread.Sleep(500);
                int simdi = Environment.TickCount, gecen = unchecked(simdi - onceki); onceki = simdi;
                if (gecen > 10000 || gecen < 0) { bosta = 0; continue; }      // bilgisayar uykudan yeni uyandı
                if (acikPencere > 0 || islemde > 0) { bosta = 0; continue; }
                bosta += gecen;
                if (bosta > (acilan == 0 ? ACILMA_SN : kapanan >= acilan ? kapanmaSn : HABERSIZ_SN) * 1000) break;
            }
            dinleyici.Stop();
            depo.Excel.SonKez();
            return 0;
        }

        static TcpListener Dinle(int p)
        {
            try { TcpListener d = new TcpListener(IPAddress.Loopback, p); d.Start(50); return d; }     // Loopback: sadece bu bilgisayar bağlanabilir
            catch (SocketException) { return null; }
        }

        static bool ZatenAcik(int p)
        {
            try
            {
                HttpWebRequest r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + p + "/__kimlik");
                r.Proxy = null; r.Timeout = 1500; r.ReadWriteTimeout = 1500;
                using (WebResponse c = r.GetResponse())
                using (StreamReader o = new StreamReader(c.GetResponseStream())) return o.ReadToEnd() == kimlik;
            }
            catch (WebException) { return false; }
            catch (IOException) { return false; }
        }

        /* ---------- Pencere ---------- */
        static void TarayiciAc(int p)
        {
            string adres = "http://127.0.0.1:" + p + "/" + SAYFA;
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] adaylar = {
                ProgramYolu("msedge.exe"), pf86 + @"\Microsoft\Edge\Application\msedge.exe", pf + @"\Microsoft\Edge\Application\msedge.exe",
                ProgramYolu("chrome.exe"), pf + @"\Google\Chrome\Application\chrome.exe", pf86 + @"\Google\Chrome\Application\chrome.exe" };
            foreach (string y in adaylar)
            {
                if (string.IsNullOrEmpty(y) || !File.Exists(y)) continue;
                try { Baslat(y, "--app=" + adres); return; } catch (Exception) { }   // açılamadıysa sıradaki tarayıcı
            }
            Baslat(adres, "");      // Edge / Chrome yoksa varsayılan tarayıcı
        }
        static void Baslat(string dosya, string parametre)
        {
            // UseShellExecute: tarayıcı bu programın kapısını (portunu) devralmasın
            ProcessStartInfo b = new ProcessStartInfo(dosya, parametre); b.UseShellExecute = true;
            using (Process.Start(b)) { }
        }
        static string ProgramYolu(string exe)
        {
            foreach (RegistryKey k in new RegistryKey[] { Registry.CurrentUser, Registry.LocalMachine })
                using (RegistryKey a = k.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + exe))
                {
                    string y = a == null ? null : a.GetValue(null) as string;
                    if (!string.IsNullOrEmpty(y) && File.Exists(y.Trim('"'))) return y.Trim('"');
                }
            return null;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int MessageBoxW(IntPtr pencere, string metin, string baslik, uint tur);
        static void Mesaj(string metin)
        {
            try { MessageBoxW(IntPtr.Zero, metin, "Tabanca Bağlantı Rehberi", 0x30 | 0x10000 | 0x40000); }   // uyarı simgesi, öne getir
            catch (TypeLoadException) { Console.Error.WriteLine(metin); }      // Windows dışında (deneme)
        }

        /* ---------- İstekler ---------- */
        static void Baglanti(object o)
        {
            TcpClient c = (TcpClient)o;
            Interlocked.Increment(ref islemde);
            bool sayildi = true;
            try
            {
                c.NoDelay = true; c.ReceiveTimeout = 20000; c.SendTimeout = 20000;
                using (NetworkStream ag = c.GetStream())
                {
                    try
                    {
                        Istek q = Istek.Oku(ag);
                        if (q == null) return;
                        if (q.Yol == "/__canli" && AdresUygun(q)) { Interlocked.Decrement(ref islemde); sayildi = false; Canli(c, ag); return; }
                        Cevapla(q, ag);
                    }
                    catch (HttpHatasi h) { Yanit.Json(ag, h.Kod, h.Govde()); }
                    catch (UnauthorizedAccessException) { Yanit.Json(ag, 403, new HttpHatasi(403, "Bu klasöre yazma iznin yok: " + depo.Src).Govde()); }
                    catch (IOException e)
                    {
                        if (e.InnerException is SocketException) return;      // pencere kapanmış
                        Yanit.Json(ag, 500, new HttpHatasi(500, e.Message).Govde());
                    }
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
            finally { if (sayildi) Interlocked.Decrement(ref islemde); c.Close(); }
        }

        // Sayfa açık olduğu sürece duran bağlantı: program, pencerenin kapandığını buradan anlar
        static void Canli(TcpClient c, NetworkStream ag)
        {
            Interlocked.Increment(ref acikPencere); Interlocked.Increment(ref acilan);
            try
            {
                Yanit.Bas(ag, 200, "text/event-stream; charset=utf-8", -1);
                byte[] nabiz = Encoding.ASCII.GetBytes(": \n\n");
                for (int i = 0; ; i++)
                {
                    if (i % 10 == 0) ag.Write(nabiz, 0, nabiz.Length);
                    if (c.Client.Poll(1000000, SelectMode.SelectRead) && c.Client.Available == 0) return;   // en fazla 1 sn bekler
                }
            }
            finally { Interlocked.Decrement(ref acikPencere); }
        }

        static bool AdresUygun(Istek q)
        {
            string h = q.Baslik("Host");
            return h == "127.0.0.1:" + port || h == "localhost:" + port;
        }

        static void Cevapla(Istek q, NetworkStream ag)
        {
            // başka web siteleri bu programı kullanamasın
            if (!AdresUygun(q)) throw new HttpHatasi(403, "Geçersiz adres.");
            string kaynak = q.Baslik("Origin");
            if (q.Metot == "POST" && kaynak != "http://127.0.0.1:" + port && kaynak != "http://localhost:" + port) throw new HttpHatasi(403, "Geçersiz kaynak.");
            if (q.Metot != "GET" && q.Metot != "POST") throw new HttpHatasi(405, "Desteklenmeyen istek.");

            if (q.Yol == "/__kimlik") { Yanit.Metin(ag, 200, "text/plain; charset=utf-8", kimlik); return; }
            if (q.Yol == "/__kapandi" && q.Metot == "POST") { Interlocked.Increment(ref kapanan); Yanit.Metin(ag, 200, "text/plain", ""); return; }
            if (q.Yol == "/__kisayol" && q.Metot == "POST")
            {
                Nesne k = new Nesne(); k["status"] = "ok"; k["kisayol"] = Kisayol.Olustur(Assembly.GetExecutingAssembly().Location);
                Yanit.Json(ag, 200, k); return;
            }
            if (q.Yol == "/src/kaydet.php")
            {
                string anahtar = q.Baslik("X-Edit-Key") ?? "";
                if (q.Baslik("X-Edit-Key-Enc") == "uri") anahtar = Uri.UnescapeDataString(anahtar);
                if (q.Metot == "GET")
                {
                    Nesne d = depo.Oku(), pr = new Nesne();
                    pr["surum"] = SURUM; pr["klasor"] = depo.Src; pr["excel"] = ExcelListesi.AD; pr["excelZaman"] = depo.Excel.Zaman; pr["excelAcik"] = depo.Excel.Acik; pr["pencere"] = acikPencere;
                    d["_periodic"] = depo.SonDonem(); d["_program"] = pr;
                    Yanit.Json(ag, 200, d);
                }
                else if (q.Sorguda("gorsel=1")) Yanit.Json(ag, 200, depo.GorselYaz(q.Govde, anahtar));
                else Yanit.Json(ag, 200, depo.Kaydet(q.Govde, anahtar, q.Sorguda("force=1")));
                return;
            }
            if (q.Metot != "GET") throw new HttpHatasi(405, "Desteklenmeyen istek.");
            DosyaGonder(ag, q.Yol == "/" ? "/" + SAYFA : q.Yol);
        }

        static void DosyaGonder(NetworkStream ag, string yol)
        {
            string ad = Uri.UnescapeDataString(yol).TrimStart('/');
            string tur = Yanit.Tur(Path.GetExtension(ad));
            if (tur == null || ad.IndexOfAny(new char[] { '\\', ':', '\0', '*', '?' }) >= 0) throw new HttpHatasi(404, "Dosya yok.");
            string tam = Path.GetFullPath(kok + ad.Replace('/', Path.DirectorySeparatorChar));
            if (!tam.StartsWith(kok, StringComparison.OrdinalIgnoreCase) || !File.Exists(tam)) throw new HttpHatasi(404, "Dosya yok.");
            Yanit.Bayt(ag, 200, tur, Araclar.BaytOku(tam));
        }
    }

    /* ================== HTTP ================== */
    sealed class HttpHatasi : Exception
    {
        public readonly int Kod;
        public Nesne Sunucu;       // 409: sunucudaki güncel veri
        public HttpHatasi(int kod, string mesaj) : base(mesaj) { Kod = kod; }
        public Nesne Govde()
        {
            Nesne n = new Nesne(); n["status"] = Kod == 409 ? "conflict" : "error"; n["message"] = Message;
            if (Sunucu != null) n["server"] = Sunucu;
            return n;
        }
    }

    sealed class Istek
    {
        const int EN_BUYUK_GOVDE = 40 * 1024 * 1024;
        public string Metot, Yol, Sorgu = "";
        public byte[] Govde = new byte[0];
        readonly Dictionary<string, string> basliklar = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string Baslik(string ad) { string d; return basliklar.TryGetValue(ad, out d) ? d : null; }
        public bool Sorguda(string parca) { return Array.IndexOf(Sorgu.Split('&'), parca) >= 0; }

        public static Istek Oku(Stream ag)
        {
            BufferedStream s = new BufferedStream(ag, 8192);
            StringBuilder b = new StringBuilder(); int son = 0;
            while (son < 4)      // \r\n\r\n
            {
                int x = s.ReadByte();
                if (x < 0) return null;
                b.Append((char)x);
                son = x == (son % 2 == 0 ? '\r' : '\n') ? son + 1 : x == '\r' ? 1 : 0;
                if (b.Length > 65536) throw new HttpHatasi(431, "İstek başlığı çok uzun.");
            }
            string[] satir = b.ToString().Split(new string[] { "\r\n" }, StringSplitOptions.None);
            string[] ilk = satir[0].Split(' ');
            if (ilk.Length < 3) throw new HttpHatasi(400, "Geçersiz istek.");
            Istek q = new Istek(); q.Metot = ilk[0];
            int soru = ilk[1].IndexOf('?');
            q.Yol = soru < 0 ? ilk[1] : ilk[1].Substring(0, soru);
            if (soru >= 0) q.Sorgu = ilk[1].Substring(soru + 1);
            for (int i = 1; i < satir.Length; i++)
            {
                int iki = satir[i].IndexOf(':');
                if (iki > 0) q.basliklar[satir[i].Substring(0, iki).Trim()] = satir[i].Substring(iki + 1).Trim();
            }
            int uzunluk;
            if (int.TryParse(q.Baslik("Content-Length") ?? "0", NumberStyles.None, CultureInfo.InvariantCulture, out uzunluk) && uzunluk > 0)
            {
                if (uzunluk > EN_BUYUK_GOVDE) throw new HttpHatasi(413, "Veri çok büyük.");
                q.Govde = new byte[uzunluk];
                for (int al = 0; al < uzunluk; )
                {
                    int n = s.Read(q.Govde, al, uzunluk - al);
                    if (n <= 0) return null;       // yarım kaldı
                    al += n;
                }
            }
            return q;
        }
    }

    static class Yanit
    {
        public static string Tur(string uzanti)
        {
            switch ((uzanti ?? "").ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".js": return "text/javascript; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".ico": return "image/x-icon";
                case ".png": return "image/png";
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".webp": return "image/webp";
                case ".gif": return "image/gif";
                default: return null;
            }
        }
        static string Ad(int kod)
        {
            switch (kod)
            {
                case 200: return "OK"; case 400: return "Bad Request"; case 401: return "Unauthorized"; case 403: return "Forbidden"; case 404: return "Not Found";
                case 405: return "Method Not Allowed"; case 409: return "Conflict"; case 413: return "Payload Too Large"; case 503: return "Service Unavailable";
                default: return kod < 500 ? "Error" : "Internal Server Error";
            }
        }
        public static void Bas(Stream s, int kod, string tur, long uzunluk)
        {
            string b = "HTTP/1.1 " + kod + " " + Ad(kod) + "\r\nContent-Type: " + tur + "\r\n" + (uzunluk < 0 ? "" : "Content-Length: " + uzunluk + "\r\n") +
                       "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nConnection: close\r\n\r\n";
            byte[] h = Encoding.ASCII.GetBytes(b); s.Write(h, 0, h.Length);
        }
        public static void Bayt(Stream s, int kod, string tur, byte[] veri) { Bas(s, kod, tur, veri.Length); s.Write(veri, 0, veri.Length); s.Flush(); }
        public static void Metin(Stream s, int kod, string tur, string metin) { Bayt(s, kod, tur, Araclar.Utf8.GetBytes(metin)); }
        public static void Json(Stream s, int kod, Nesne n) { Metin(s, kod, "application/json; charset=utf-8", TabancaRehberi.Json.Yaz(n, false)); }
    }

    /* ================== VERİ (src klasörü) ================== */
    sealed class Depo
    {
        const string JS_BASLIK = "// Otomatik oluşturulur, elle düzenlemeyin. Asıl veri: tabanca_makine_veriler.json\nwindow.TABANCA_VERI = ";
        const int YEDEK_SAYISI = 50, YEDEK_ARASI_DK = 10, DONEM_GUN = 182;
        readonly string json, js, yedek, donem;
        public readonly string Src;
        public readonly ExcelListesi Excel;
        readonly object sira = new object();

        public Depo(string kok)
        {
            Src = Path.Combine(kok, "src"); Excel = new ExcelListesi(kok, this);
            json = Path.Combine(Src, "tabanca_makine_veriler.json"); js = Path.Combine(Src, "veri.js");
            yedek = Path.Combine(Src, "yedek"); donem = Path.Combine(yedek, "6aylik");
        }
        public bool VeriVar { get { return File.Exists(json) || File.Exists(js); } }

        // İki dosyadan en son kaydedileni kullan: biri eski kalmış olsa da güncel veri açılır
        public Nesne Oku()
        {
            for (int deneme = 0; ; deneme++)
            {
                bool bozuk = false;
                Nesne a = Coz(json, ref bozuk), b = Coz(js, ref bozuk);
                if (deneme < 3 && (bozuk || (a == null && b == null))) { Thread.Sleep(300); continue; }   // o anda başka bilgisayar yazıyor olabilir
                if (a == null && b == null)
                {
                    if (bozuk) throw new HttpHatasi(500, "Veri dosyası bozuk. src\\yedek klasöründeki son yedeği geri yükle.");
                    throw new HttpHatasi(503, "Sunucudaki klasöre ulaşılamıyor: " + Src);
                }
                Nesne d = a == null ? b : b == null ? a : Zaman(b) > Zaman(a) ? b : a;
                if (!d.ContainsKey("_rev") || d["_rev"] == null) d["_rev"] = 0;
                return d;
            }
        }
        static Nesne Coz(string yol, ref bool bozuk)
        {
            byte[] v = Araclar.BaytOku(yol);
            if (v == null) return null;
            string t = Araclar.Utf8.GetString(v); int i = t.IndexOf('{'), j = t.LastIndexOf('}');
            Nesne n = null;
            if (i >= 0 && j > i) try { n = Json.Coz(t.Substring(i, j - i + 1)) as Nesne; } catch (ArgumentException) { } catch (InvalidOperationException) { }
            if (n == null || !(Al(n, "machines") is IList)) { bozuk = true; return null; }
            return n;
        }
        public static object Al(Nesne n, string ad) { object d; return n != null && n.TryGetValue(ad, out d) ? d : null; }
        static int Sayi(object o) { int s; return o != null && int.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out s) ? s : 0; }
        public static DateTimeOffset Zaman(Nesne n)
        {
            DateTimeOffset z;
            return DateTimeOffset.TryParse(Al(n, "updatedAt") as string ?? "", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out z) ? z : DateTimeOffset.MinValue;
        }

        static void SifreKontrol(Nesne mevcut, string anahtar)
        {
            string tuz = "tabanca", ozet = Araclar.Sha256("tabanca" + "1234");      // sayfadaki ve kaydet.php'deki varsayılan şifre
            Nesne ayar = Al(mevcut, "settings") as Nesne;
            string h = Al(ayar, "passHash") as string;
            if (!string.IsNullOrEmpty(h)) { tuz = Al(ayar, "passSalt") as string ?? ""; ozet = h; }
            if (!string.Equals(Araclar.Sha256(tuz + anahtar), ozet, StringComparison.OrdinalIgnoreCase)) throw new HttpHatasi(401, "Şifre yanlış veya girilmedi.");
        }

        // Aynı anda iki bilgisayar yazmasın
        FileStream AgKilidi()
        {
            for (int i = 0; ; i++)
            {
                try { return new FileStream(json + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
                catch (IOException)
                {
                    if (!Directory.Exists(Src)) throw new HttpHatasi(503, "Sunucudaki klasöre ulaşılamıyor: " + Src);
                    if (i >= 50) throw new HttpHatasi(503, "Dosya şu an başka bir bilgisayarda kullanılıyor, birazdan yeniden denenecek.");
                    Thread.Sleep(100);
                }
            }
        }

        public Nesne Kaydet(byte[] govde, string anahtar, bool zorla)
        {
            Nesne gelen = null;
            try { gelen = Json.Coz(Araclar.Utf8.GetString(govde)) as Nesne; } catch (ArgumentException) { } catch (InvalidOperationException) { }
            if (gelen == null || !(Al(gelen, "machines") is IList) || !(Al(gelen, "templates") is Nesne)) throw new HttpHatasi(400, "Geçersiz veri.");
            lock (sira)
                using (AgKilidi())
                {
                    Nesne mevcut = Oku(); int rev = Sayi(Al(mevcut, "_rev"));
                    SifreKontrol(mevcut, anahtar);
                    if (!zorla && Sayi(Al(gelen, "_rev")) != rev)
                    {
                        HttpHatasi h = new HttpHatasi(409, "Veri siz açtıktan sonra başka biri tarafından değiştirildi."); h.Sunucu = mevcut; throw h;
                    }
                    Yedekle(mevcut, gelen, rev);
                    string zaman = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
                    gelen["_rev"] = rev + 1; gelen["updatedAt"] = zaman; gelen.Remove("_periodic"); gelen.Remove("_program");
                    string metin = Json.Yaz(gelen, true);
                    Araclar.GuvenliYaz(json, Araclar.Utf8.GetBytes(metin), true);
                    Araclar.GuvenliYaz(js, Araclar.Utf8.GetBytes(JS_BASLIK + metin + ";\n"), true);     // HTML'i doğrudan açanlar bunu okur
                    DonemYedegi(metin);
                    Excel.Yenile();
                    Nesne y = new Nesne(); y["status"] = "ok"; y["rev"] = rev + 1; y["updatedAt"] = zaman; y["periodic"] = SonDonem();
                    return y;
                }
        }

        /* ---------- Yedekler ---------- */
        static int Tabancali(Nesne n) { int s = 0; foreach (object m in (IList)Al(n, "machines")) if (!string.IsNullOrEmpty(Al(m as Nesne, "brand") as string)) s++; return s; }
        void Yedekle(Nesne mevcut, Nesne gelen, int rev)
        {
            Directory.CreateDirectory(yedek);
            string[] eski = Directory.GetFiles(yedek, "veri_*.json"); Array.Sort(eski, StringComparer.Ordinal);
            // Her küçük değişiklikte değil, 10 dakikada bir yedek al ki eski günlere de dönülebilsin.
            // Makine ya da tabanca azalıyorsa (toplu silme, yanlış yedek yükleme) her zaman al.
            bool azaliyor = ((IList)Al(gelen, "machines")).Count < ((IList)Al(mevcut, "machines")).Count || Tabancali(gelen) < Tabancali(mevcut);
            DateTime son;
            if (!azaliyor && eski.Length > 0 && DateTime.TryParseExact(Path.GetFileName(eski[eski.Length - 1]).PadRight(20).Substring(5, 15), "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out son)
                && DateTime.Now >= son && (DateTime.Now - son).TotalMinutes < YEDEK_ARASI_DK) return;
            string ad = "veri_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + "_r" + rev + ".json";
            Araclar.GuvenliYaz(Path.Combine(yedek, ad), Araclar.Utf8.GetBytes(Json.Yaz(mevcut, true)), true);
            for (int i = 0; i < eski.Length + 1 - YEDEK_SAYISI; i++) try { File.Delete(eski[i]); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        public string SonDonem()     // yedek/6aylik içindeki son kalıcı yedeğin tarihi (YYYY-AA-GG) veya ""
        {
            string son = "";
            if (Directory.Exists(donem)) foreach (string f in Directory.GetFiles(donem, "donem_*.json"))
                {
                    Match m = Regex.Match(f, @"donem_(\d{4}-\d{2}-\d{2})\.json$");
                    if (m.Success && string.CompareOrdinal(m.Groups[1].Value, son) > 0) son = m.Groups[1].Value;
                }
            return son;
        }
        void DonemYedegi(string metin)      // 6 ayda bir, hiç silinmeyen yedek
        {
            string son = SonDonem(); DateTime t;
            if (DateTime.TryParseExact(son, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) && (DateTime.Today - t).TotalDays < DONEM_GUN) return;
            Directory.CreateDirectory(donem);
            Araclar.GuvenliYaz(Path.Combine(donem, "donem_" + DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".json"), Araclar.Utf8.GetBytes(metin), true);
        }

        /* ---------- Görsel ---------- */
        public Nesne GorselYaz(byte[] govde, string anahtar)
        {
            SifreKontrol(Oku(), anahtar);
            Nesne g = null; try { g = Json.Coz(Araclar.Utf8.GetString(govde)) as Nesne; } catch (ArgumentException) { } catch (InvalidOperationException) { }
            Match m = Regex.Match(Al(g, "data") as string ?? "", @"^data:image/(jpeg|png|webp);base64,");
            if (!m.Success) throw new HttpHatasi(400, "Sadece JPG, PNG veya WEBP yüklenebilir.");
            byte[] v; try { v = Convert.FromBase64String(((string)g["data"]).Substring(m.Length)); } catch (FormatException) { throw new HttpHatasi(400, "Görsel dosyası okunamadı."); }
            string ad = Regex.Replace(Al(g, "name") as string ?? "gorsel", "[^A-Za-z0-9_-]+", "_").Trim('_');
            if (ad.Length > 40) ad = ad.Substring(0, 40);
            if (ad == "") ad = "gorsel";
            ad += "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + "_" + Araclar.Hex(v).Substring(0, 6) + "." + (m.Groups[1].Value == "jpeg" ? "jpg" : m.Groups[1].Value);
            string klasor = Path.Combine(Src, "gorseller"); Directory.CreateDirectory(klasor);
            Araclar.GuvenliYaz(Path.Combine(klasor, ad), v, true);
            Nesne y = new Nesne(); y["status"] = "ok"; y["path"] = "gorseller/" + ad; return y;
        }
    }

    /* ================== EXCEL (Tabanca_Listesi.xlsx) ==================
       Verinin Excel kopyası. Her kayıttan sonra arka planda yeniden yazılır.
       Dosya birinin ekranında açıksa beklenir, kapatılınca güncellenir. */
    sealed class ExcelListesi
    {
        public const string AD = "Tabanca_Listesi.xlsx";
        const int BEKLE_MS = 2000, TEKRAR_MS = 20000;
        // Sayfadaki BASE_COLORS ile aynı
        static readonly string[,] RENKLER = {
            { "Kahverengi", "795548" }, { "Siyah", "111827" }, { "Beyaz", "F9FAFB" }, { "Yeşil", "16A34A" }, { "Kırmızı", "DC2626" }, { "Turuncu", "F97316" },
            { "Sarı", "EAB308" }, { "Gri", "9CA3AF" }, { "Mavi", "2563EB" }, { "Mor", "9333EA" }, { "Pembe", "EC4899" } };
        // hücre biçimleri (styles.xml içindeki sıra); kablo renkleri RENK_ILK'ten başlar
        const int DUZ = 0, BASLIK = 1, NOT = 2, KALIN = 3, TAMAM = 4, RENK_ILK = 5;

        readonly string yol; readonly Depo depo;
        readonly AutoResetEvent haber = new AutoResetEvent(false);
        readonly object yaziyor = new object();
        volatile bool bekleyen;
        public volatile bool Acik;                 // dosya şu an Excel'de açık, güncellenemedi
        public string Zaman;                       // son yazılma zamanı

        public ExcelListesi(string kok, Depo depo) { yol = Path.Combine(kok, AD); this.depo = depo; }

        public void Basla()
        {
            Thread t = new Thread(delegate()
            {
                try     // son kayıttan eski kalmışsa (o gün Excel'de açıktı vb.) güncelle
                {
                    if (File.Exists(yol)) Zaman = File.GetLastWriteTimeUtc(yol).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
                    bekleyen = !File.Exists(yol) || File.GetLastWriteTimeUtc(yol) < Depo.Zaman(depo.Oku()).UtcDateTime;
                }
                catch (Exception) { }
                while (true)
                {
                    if (!bekleyen) haber.WaitOne();
                    if (!Acik) while (haber.WaitOne(BEKLE_MS)) { }      // üst üste değişikliklerde bir kez yaz
                    if (!Yaz()) haber.WaitOne(TEKRAR_MS);
                }
            });
            t.IsBackground = true; t.Start();
        }
        public void Yenile() { bekleyen = true; haber.Set(); }
        public void SonKez() { if (bekleyen) Yaz(); }                   // program kapanırken

        bool Yaz()
        {
            lock (yaziyor)
            {
                if (!bekleyen) return true;
                try
                {
                    bekleyen = false;
                    Araclar.GuvenliYaz(yol, Uret(depo.Oku()), false);
                    Acik = false; Zaman = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
                    return true;
                }
                // Excel yazılamasa da asıl kayıt etkilenmez
                catch (UnauthorizedAccessException) { return true; }                    // sadece izleyen, yazma izni olmayan kullanıcı
                catch (Exception) { bekleyen = true; Acik = File.Exists(yol); return false; }
            }
        }

        /* ---------- İçerik ---------- */
        sealed class Sayfa
        {
            public string Ad; public double[] Genislik; public readonly StringBuilder Satirlar = new StringBuilder(); public int Satir, Sutun;
            public void Ekle(params object[] h)      // sırayla: metin, biçim, metin, biçim…
            {
                Satir++; Satirlar.Append("<row r=\"").Append(Satir).Append("\">");
                for (int i = 0; i < h.Length; i += 2)
                {
                    string t = Temiz(Convert.ToString(h[i], CultureInfo.InvariantCulture)); int b = (int)h[i + 1];
                    if (t == "" && b == DUZ) continue;
                    Satirlar.Append("<c r=\"").Append(Harf(i / 2)).Append(Satir).Append("\" s=\"").Append(b).Append(h[i] is int ? "\"><v>" + t + "</v></c>" : "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + t + "</t></is></c>");
                }
                Satirlar.Append("</row>");
            }
            public void Baslik(string aciklama, params string[] ad)
            {
                Sutun = ad.Length; Ekle(aciklama, NOT);
                object[] h = new object[ad.Length * 2]; for (int i = 0; i < ad.Length; i++) { h[2 * i] = ad[i]; h[2 * i + 1] = BASLIK; }
                Ekle(h);
            }
        }
        static string Harf(int i) { return i < 26 ? ((char)('A' + i)).ToString() : Harf(i / 26 - 1) + (char)('A' + i % 26); }
        static string Temiz(string t)
        {
            StringBuilder b = new StringBuilder();
            foreach (char c in t ?? "")
                switch (c)
                {
                    case '&': b.Append("&amp;"); break;
                    case '<': b.Append("&lt;"); break;
                    case '>': b.Append("&gt;"); break;
                    case '"': b.Append("&quot;"); break;
                    default: if (c >= ' ' && c < '\uD800' || c > '\uDFFF' && c < '\uFFFE' || c == '\n' || c == '\t') b.Append(c); else if (char.IsSurrogate(c)) b.Append(c); break;
                }
            return b.ToString();
        }
        static string M(Nesne n, string ad) { return Convert.ToString(Depo.Al(n, ad), CultureInfo.InvariantCulture) ?? ""; }
        static bool Evet(Nesne n, string ad) { object o = Depo.Al(n, ad); return o is bool && (bool)o; }

        static byte[] Uret(Nesne veri)
        {
            // renkler: sabit liste + kullanıcının ekledikleri
            List<string> renkAd = new List<string>(), renkKod = new List<string>();
            for (int i = 0; i < RENKLER.GetLength(0); i++) { renkAd.Add(RENKLER[i, 0]); renkKod.Add(RENKLER[i, 1]); }
            foreach (object o in Depo.Al(veri, "colors") as IList ?? new object[0])
            {
                string ad = M(o as Nesne, "name"), kod = M(o as Nesne, "hex").TrimStart('#').ToUpperInvariant();
                if (ad != "" && !renkAd.Contains(ad) && Regex.IsMatch(kod, "^[0-9A-F]{6}$")) { renkAd.Add(ad); renkKod.Add(kod); }
            }
            Func<string, int> bicim = delegate(string ad) { int i = renkAd.IndexOf(ad); return i < 0 ? DUZ : RENK_ILK + i; };

            // tabancası olan makineler önce; aynı makinenin tabancaları alt alta
            List<Nesne> makineler = new List<Nesne>();
            foreach (object o in (IList)Depo.Al(veri, "machines")) if (o is Nesne) makineler.Add((Nesne)o);
            List<Nesne> atanmis = makineler.FindAll(delegate(Nesne m) { return M(m, "brand") != ""; });
            DateTimeOffset z = Depo.Zaman(veri);
            string aciklama = "Tabanca Bağlantı Rehberi — son kayıt: " + (z == DateTimeOffset.MinValue ? "—" : z.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)) +
                              ". Bu dosya programdan kendiliğinden yazılır; değişikliği programda yap, burada yazılan bir sonraki kayıtta silinir.";
            Func<Nesne, int> no = delegate(Nesne m) { int n; return int.TryParse(M(m, "gunNo"), out n) && n > 1 ? n : 1; };

            Sayfa b = new Sayfa(); b.Ad = "Bağlantılar"; b.Genislik = new double[] { 13, 14, 38, 10, 12, 14, 10, 8, 15, 26, 42, 16, 14, 14, 10 };
            b.Baslik(aciklama, "Bölge", "Makine Kodu", "Makine Adı", "Tabanca No", "Marka", "Tabanca Kodu", "Blok", "Pin", "Grup", "Sinyal", "Açıklama", "Adres", "Kablo Rengi", "2. Renk", "Kablo No");
            Sayfa k = new Sayfa(); k.Ad = "Köprüler"; k.Genislik = new double[] { 14, 38, 10, 14, 18, 18, 14 };
            k.Baslik(aciklama, "Makine Kodu", "Makine Adı", "Tabanca No", "Tabanca Kodu", "Uç 1", "Uç 2", "Köprü Rengi");
            foreach (Nesne m in atanmis)
            {
                foreach (object o in Depo.Al(m, "pins") as IList ?? new object[0])
                {
                    Nesne p = o as Nesne; if (p == null) continue;
                    string tip = M(p, "wireType"), r1 = tip == "numbered" ? "Siyah" : M(p, "color"), r2 = tip == "dual" ? M(p, "color2") : "";
                    if (r1 == "Boş") r1 = "";
                    if (r2 == "Boş") r2 = "";
                    b.Ekle(M(m, "region"), DUZ, M(m, "code"), KALIN, M(m, "name"), DUZ, no(m), DUZ, M(m, "brand"), DUZ, M(m, "gunCode"), KALIN, M(p, "block"), DUZ, M(p, "pin"), KALIN, M(p, "group"), DUZ,
                           M(p, "sig"), DUZ, M(p, "desc"), DUZ, M(p, "addr"), KALIN, r1, bicim(r1), r2, bicim(r2), tip == "numbered" ? M(p, "wireNo") : "", KALIN);
                }
                foreach (object o in Depo.Al(m, "bridges") as IList ?? new object[0])
                {
                    Nesne g = o as Nesne; if (g == null) continue;
                    k.Ekle(M(m, "code"), KALIN, M(m, "name"), DUZ, no(m), DUZ, M(m, "gunCode"), DUZ, M(g, "a").Replace('|', ' ').Trim(), KALIN, M(g, "b").Replace('|', ' ').Trim(), KALIN, M(g, "color"), bicim(M(g, "color")));
                }
            }
            Sayfa l = new Sayfa(); l.Ad = "Makineler"; l.Genislik = new double[] { 13, 14, 44, 10, 12, 14, 9, 16, 60 };
            l.Baslik(aciklama, "Bölge", "Makine Kodu", "Makine Adı", "Tabanca No", "Marka", "Tabanca Kodu", "Kritik", "Bağlantı", "Not");
            foreach (List<Nesne> grup in new List<Nesne>[] { atanmis, makineler.FindAll(delegate(Nesne m) { return M(m, "brand") == ""; }) })
                foreach (Nesne m in grup)
                {
                    bool var = M(m, "brand") != "", tamam = var && Evet(m, "done");
                    l.Ekle(M(m, "region"), DUZ, M(m, "code"), KALIN, M(m, "name"), DUZ, var ? (object)no(m) : "", DUZ, M(m, "brand"), DUZ, M(m, "gunCode"), KALIN, Evet(m, "critical") ? "Evet" : "", DUZ,
                           !var ? "Tabanca yok" : tamam ? "Tamam" : "Bekliyor", tamam ? TAMAM : DUZ, M(m, "note"), DUZ);
                }
            return Paketle(new Sayfa[] { b, l, k }, renkKod);
        }

        /* ---------- xlsx paketi (zip içinde XML) ---------- */
        static bool AcikRenk(string kod) { return Convert.ToInt32(kod.Substring(0, 2), 16) * 299 + Convert.ToInt32(kod.Substring(2, 2), 16) * 587 + Convert.ToInt32(kod.Substring(4, 2), 16) * 114 > 150000; }
        static byte[] Paketle(Sayfa[] sayfalar, List<string> renkler)
        {
            const string BAS = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n", ANA = "http://schemas.openxmlformats.org/spreadsheetml/2006/main",
                         ILISKI = "http://schemas.openxmlformats.org/officeDocument/2006/relationships", PAKET = "http://schemas.openxmlformats.org/package/2006/";
            StringBuilder tur = new StringBuilder(), kitap = new StringBuilder(), adlar = new StringBuilder(), bag = new StringBuilder();
            using (MemoryStream cikti = new MemoryStream())
            {
                using (ZipArchive zip = new ZipArchive(cikti, ZipArchiveMode.Create, true))
                {
                    for (int i = 0; i < sayfalar.Length; i++)
                    {
                        Sayfa s = sayfalar[i]; int n = i + 1; string son = Harf(s.Sutun - 1), filtre = "A2:" + son + Math.Max(3, s.Satir);
                        StringBuilder x = new StringBuilder(BAS).Append("<worksheet xmlns=\"" + ANA + "\"><sheetViews><sheetView " + (i == 0 ? "tabSelected=\"1\" " : "") + "workbookViewId=\"0\"><pane ySplit=\"2\" topLeftCell=\"A3\" activePane=\"bottomLeft\" state=\"frozen\"/><selection pane=\"bottomLeft\" activeCell=\"A3\" sqref=\"A3\"/></sheetView></sheetViews><sheetFormatPr defaultRowHeight=\"15\"/><cols>");
                        for (int c = 0; c < s.Genislik.Length; c++) x.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + s.Genislik[c].ToString(CultureInfo.InvariantCulture) + "\" customWidth=\"1\"/>");
                        x.Append("</cols><sheetData>").Append(s.Satirlar).Append("</sheetData>")
                         // sadece okunur: buraya yazılan bir sonraki kayıtta silineceği için (süzme ve sütun genişletme serbest)
                         .Append("<sheetProtection sheet=\"1\" objects=\"1\" scenarios=\"1\" formatCells=\"0\" formatColumns=\"0\" formatRows=\"0\" sort=\"0\" autoFilter=\"0\"/>")
                         .Append("<autoFilter ref=\"" + filtre + "\"/><pageMargins left=\"0.4\" right=\"0.4\" top=\"0.5\" bottom=\"0.5\" header=\"0.3\" footer=\"0.3\"/><pageSetup paperSize=\"9\" orientation=\"landscape\"/></worksheet>");
                        Koy(zip, "xl/worksheets/sheet" + n + ".xml", x.ToString());
                        tur.Append("<Override PartName=\"/xl/worksheets/sheet" + n + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                        kitap.Append("<sheet name=\"" + Temiz(s.Ad) + "\" sheetId=\"" + n + "\" r:id=\"rId" + n + "\"/>");
                        adlar.Append("<definedName name=\"_xlnm._FilterDatabase\" localSheetId=\"" + i + "\" hidden=\"1\">'" + Temiz(s.Ad) + "'!$A$2:$" + son + "$" + Math.Max(3, s.Satir) + "</definedName>");
                        bag.Append("<Relationship Id=\"rId" + n + "\" Type=\"" + ILISKI + "/worksheet\" Target=\"worksheets/sheet" + n + ".xml\"/>");
                    }
                    StringBuilder font = new StringBuilder(), dolgu = new StringBuilder(), xf = new StringBuilder();
                    foreach (string r in renkler)
                    {
                        dolgu.Append("<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF" + r + "\"/><bgColor indexed=\"64\"/></patternFill></fill>");
                        xf.Append("<xf numFmtId=\"0\" fontId=\"" + (AcikRenk(r) ? 3 : 1) + "\" fillId=\"" + (4 + renkler.IndexOf(r)) + "\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\"/></xf>");
                    }
                    font.Append("<font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FFFFFFFF\"/><name val=\"Calibri\"/></font><font><i/><sz val=\"10\"/><color rgb=\"FF475569\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><color rgb=\"FF111827\"/><name val=\"Calibri\"/></font>");
                    Koy(zip, "xl/styles.xml", BAS + "<styleSheet xmlns=\"" + ANA + "\"><fonts count=\"4\">" + font + "</fonts><fills count=\"" + (4 + renkler.Count) + "\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                        "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FF1E3A8A\"/><bgColor indexed=\"64\"/></patternFill></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFBBF7D0\"/><bgColor indexed=\"64\"/></patternFill></fill>" + dolgu +
                        "</fills><borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border><border><left style=\"thin\"><color rgb=\"FF94A3B8\"/></left><right style=\"thin\"><color rgb=\"FF94A3B8\"/></right><top style=\"thin\"><color rgb=\"FF94A3B8\"/></top><bottom style=\"thin\"><color rgb=\"FF94A3B8\"/></bottom><diagonal/></border></borders>" +
                        "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"" + (RENK_ILK + renkler.Count) + "\">" +
                        "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                        "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\"/></xf>" +
                        "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/><xf numFmtId=\"0\" fontId=\"3\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                        "<xf numFmtId=\"0\" fontId=\"3\" fillId=\"3\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" + xf +
                        "</cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
                    int stil = sayfalar.Length + 1;
                    Koy(zip, "xl/workbook.xml", BAS + "<workbook xmlns=\"" + ANA + "\" xmlns:r=\"" + ILISKI + "\"><bookViews><workbookView activeTab=\"0\"/></bookViews><sheets>" + kitap + "</sheets><definedNames>" + adlar + "</definedNames></workbook>");
                    Koy(zip, "xl/_rels/workbook.xml.rels", BAS + "<Relationships xmlns=\"" + PAKET + "relationships\">" + bag + "<Relationship Id=\"rId" + stil + "\" Type=\"" + ILISKI + "/styles\" Target=\"styles.xml\"/></Relationships>");
                    Koy(zip, "_rels/.rels", BAS + "<Relationships xmlns=\"" + PAKET + "relationships\"><Relationship Id=\"rId1\" Type=\"" + ILISKI + "/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                    Koy(zip, "[Content_Types].xml", BAS + "<Types xmlns=\"" + PAKET + "content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                        "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" + tur + "</Types>");
                }
                return cikti.ToArray();
            }
        }
        static void Koy(ZipArchive zip, string ad, string metin)
        {
            using (Stream s = zip.CreateEntry(ad, CompressionLevel.Optimal).Open()) { byte[] v = Araclar.Utf8.GetBytes(metin); s.Write(v, 0, v.Length); }
        }
    }

    /* ================== YARDIMCILAR ================== */
    static class Araclar
    {
        public static readonly Encoding Utf8 = new UTF8Encoding(false);
        public static string Hex(byte[] v)
        {
            using (SHA256 h = SHA256.Create()) { StringBuilder b = new StringBuilder(); foreach (byte x in h.ComputeHash(v)) b.Append(x.ToString("x2")); return b.ToString(); }
        }
        public static string Sha256(string t) { return Hex(Utf8.GetBytes(t)); }

        public static byte[] BaytOku(string yol)      // yoksa null
        {
            for (int i = 0; ; i++)
            {
                try
                {
                    using (FileStream f = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (MemoryStream b = new MemoryStream()) { f.CopyTo(b); return b.ToArray(); }
                }
                catch (FileNotFoundException) { return null; }
                catch (DirectoryNotFoundException) { return null; }
                catch (IOException) { if (i >= 9) throw; Thread.Sleep(150); }
            }
        }

        // Önce geçici dosyaya yaz, sonra yer değiştir: elektrik / ağ kesilse de eski dosya bozulmaz. Sonunda okuyup kontrol et.
        public static void GuvenliYaz(string yol, byte[] veri, bool israrla)
        {
            string gecici = yol + ".tmp";
            File.WriteAllBytes(gecici, veri);
            try
            {
                for (int i = 0; ; i++)
                {
                    Exception hata;
                    try { if (File.Exists(yol)) File.Replace(gecici, yol, null); else File.Move(gecici, yol); break; }
                    catch (IOException e) { hata = e; }
                    catch (UnauthorizedAccessException e) { hata = e; }
                    if (i < (israrla ? 6 : 2)) { Thread.Sleep(150); continue; }
                    if (!israrla) throw new IOException(hata.Message);
                    File.WriteAllBytes(yol, veri);       // yer değiştirmeye izin vermeyen ağ klasörü: üzerine yaz
                    break;
                }
            }
            finally { try { if (File.Exists(gecici)) File.Delete(gecici); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            byte[] k = BaytOku(yol); bool ayni = k != null && k.Length == veri.Length;
            for (int i = 0; ayni && i < k.Length; i++) ayni = k[i] == veri[i];
            if (!ayni) throw new HttpHatasi(500, "Yazılan dosya doğrulanamadı: " + yol);
        }
    }

    static class Json
    {
        public static object Coz(string t)
        {
            JavaScriptSerializer j = new JavaScriptSerializer(); j.MaxJsonLength = int.MaxValue; j.RecursionLimit = 200;
            return j.DeserializeObject(t);
        }
        public static string Yaz(object o, bool girintili) { StringBuilder b = new StringBuilder(); Yaz(b, o, girintili ? 0 : -1); return b.ToString(); }
        static void Satir(StringBuilder b, int d) { if (d >= 0) { b.Append('\n'); b.Append(' ', d * 2); } }
        static void Yaz(StringBuilder b, object o, int d)
        {
            int ic = d < 0 ? d : d + 1; bool ilk = true;
            if (o == null) b.Append("null");
            else if (o is string) Metin(b, (string)o);
            else if (o is bool) b.Append((bool)o ? "true" : "false");
            else if (o is IDictionary)
            {
                b.Append('{');
                foreach (DictionaryEntry k in (IDictionary)o)
                {
                    if (!ilk) b.Append(','); ilk = false;
                    Satir(b, ic); Metin(b, (string)k.Key); b.Append(d < 0 ? ":" : ": "); Yaz(b, k.Value, ic);
                }
                if (!ilk) Satir(b, d); b.Append('}');
            }
            else if (o is IEnumerable)
            {
                b.Append('[');
                foreach (object x in (IEnumerable)o) { if (!ilk) b.Append(','); ilk = false; Satir(b, ic); Yaz(b, x, ic); }
                if (!ilk) Satir(b, d); b.Append(']');
            }
            else if (o is double) b.Append(((double)o).ToString("R", CultureInfo.InvariantCulture));
            else b.Append(Convert.ToString(o, CultureInfo.InvariantCulture));
        }
        static void Metin(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default: if (c < ' ' || c == '\u2028' || c == '\u2029') b.Append("\\u" + ((int)c).ToString("x4")); else b.Append(c); break;
                }
            b.Append('"');
        }
    }

    /* ================== MASAÜSTÜ KISAYOLU ================== */
    static class Kisayol
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder yol, int uzunluk, IntPtr bilgi, uint bayrak);
            void GetIDList(out IntPtr liste);
            void SetIDList(IntPtr liste);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder ad, int uzunluk);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string ad);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder klasor, int uzunluk);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string klasor);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder parametre, int uzunluk);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string parametre);
            void GetHotkey(out short tus);
            void SetHotkey(short tus);
            void GetShowCmd(out int goster);
            void SetShowCmd(int goster);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder yol, int uzunluk, out int sira);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string yol, int sira);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string yol, uint bos);
            void Resolve(IntPtr pencere, uint bayrak);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string yol);
        }

        // \\10.30.1.5\... → \\SUNUCUADI\...  Windows, IP adresiyle yazılan ağ yolunu "internet" sayar ve programı her açışta
        // "Çalıştırmak istiyor musunuz?" diye sorabilir; aynı klasör sunucunun adıyla yazılınca sormaz. Ad bulunamazsa yol aynen kalır.
        static string SunucuAdiyla(string yol)
        {
            Match m = Regex.Match(yol, @"^\\\\(\d{1,3}(?:\.\d{1,3}){3})(\\.+)$");
            if (!m.Success) return yol;
            string sonuc = yol;
            Thread t = new Thread(delegate()
            {
                try
                {
                    string ad = Dns.GetHostEntry(IPAddress.Parse(m.Groups[1].Value)).HostName.Split('.')[0], yeni = @"\\" + ad + m.Groups[2].Value;
                    if (Regex.IsMatch(ad, "^(?=.*[A-Za-z])[A-Za-z0-9-]+$") && File.Exists(yeni)) sonuc = yeni;
                }
                catch (SocketException) { }
                catch (ArgumentException) { }
            });
            t.IsBackground = true; t.Start(); t.Join(6000);
            return sonuc;
        }

        public static string Olustur(string exe)
        {
            exe = SunucuAdiyla(exe);
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Tabanca Bağlantı Rehberi.lnk");
            Exception hata = null;
            Thread t = new Thread(delegate()
            {
                try
                {
                    IShellLinkW k = (IShellLinkW)new ShellLink();
                    k.SetPath(exe); k.SetWorkingDirectory(Path.GetDirectoryName(exe)); k.SetIconLocation(exe, 0);
                    k.SetDescription("Tabanca Bağlantı Rehberi");
                    ((IPersistFile)k).Save(lnk, true);
                }
                catch (Exception e) { hata = e; }
            });
            t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
            if (hata != null) throw new HttpHatasi(500, "Kısayol oluşturulamadı: " + hata.Message);
            return lnk;
        }
    }
}
