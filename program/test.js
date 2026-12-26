/* Tabanca.exe denemesi (Node 18+).
 *   Windows : node program/test.js \\127.0.0.1\paylasim\...\Tabanca      (içinde Tabanca.exe, TABANCA_PIN.html ve src olan klasör)
 *   Linux   : node program/test.js /yol/Tabanca                          (mono ile çalıştırır)
 * Klasördeki verileri değiştirir; her zaman bir KOPYA üzerinde çalıştır. */
const http = require("http"), fs = require("fs"), path = require("path"), crypto = require("crypto"), { spawn, execFileSync } = require("child_process");
let pw = null; try { pw = require(process.env.PLAYWRIGHT || "playwright"); } catch (e) {}      // varsa arayüz de denenir
const klasor = process.argv[2], WIN = process.platform === "win32"; let PORT = 0;
const src = path.join(klasor, "src"), J = path.join(src, "tabanca_makine_veriler.json"), V = path.join(src, "veri.js"), X = path.join(klasor, "Tabanca_Listesi.xlsx");
const sleep = ms => new Promise(r => setTimeout(r, ms));
let hata = 0;
const bak = (ad, ok, ek) => { if (!ok) hata++; console.log((ok ? "OK    " : "HATA  ") + ad + (ek !== undefined ? "  [" + ek + "]" : "")); };
const sha = t => crypto.createHash("sha256").update(t, "utf8").digest("hex");
const veriJs = () => { const t = fs.readFileSync(V, "utf8"); return JSON.parse(t.slice(t.indexOf("{"), t.lastIndexOf("}") + 1)); };
const acilan = [], ac = (...ek) => { const p = WIN ? spawn(path.join(klasor, "Tabanca.exe"), ek, { stdio: "ignore" }) : spawn("mono", [path.join(klasor, "Tabanca.exe"), ...ek], { stdio: "inherit" }); acilan.push(p); return p; };
process.on("exit", () => acilan.forEach(p => p.kill("SIGKILL")));
const ps = k => execFileSync("powershell", ["-NoProfile", "-Command", "[Console]::OutputEncoding=[Text.Encoding]::UTF8; " + k], { encoding: "utf8" }).trim();
const bekle = async (kosul, sn) => { for (const son = Date.now() + sn * 1000; Date.now() < son; await sleep(200)) { let r = false; try { r = await kosul(); } catch (e) {} if (r) return true; } return false; };

// kapı numarası klasöre göre değişir: cevap verip bu klasörü gösteren programı bul
async function kapiBul() {
  const dene = await Promise.all(Array.from({ length: 2020 }, (_, i) => iste("GET", "/src/kaydet.php", { port: 47000 + i }).then(r => r.j?._program?.klasor === src ? 47000 + i : 0, () => 0)));
  return dene.find(Boolean) || 0;
}
function iste(metot, yol, { govde, basliklar = {}, port = PORT } = {}) {
  return new Promise((coz, red) => {
    const h = { Host: "127.0.0.1:" + port, ...basliklar };
    if (metot === "POST" && !("Origin" in h)) h.Origin = "http://127.0.0.1:" + port;
    if (govde) h["Content-Length"] = Buffer.byteLength(govde);
    const r = http.request({ host: "127.0.0.1", port, method: metot, path: yol, headers: h, agent: false, timeout: 20000 }, c => {
      const p = []; c.on("data", d => p.push(d)); c.on("end", () => { const b = Buffer.concat(p); let j = null; try { j = JSON.parse(b.toString("utf8")); } catch (e) {} coz({ kod: c.statusCode, b, j, h: c.headers }); });
    });
    r.on("error", red); r.on("timeout", () => r.destroy(new Error("zaman aşımı")));
    if (govde) r.write(govde); r.end();
  });
}
const API = "/src/kaydet.php", anahtar = k => ({ "X-Edit-Key": encodeURIComponent(k), "X-Edit-Key-Enc": "uri" });
const kaydet = (d, k = "1234", ek = "") => iste("POST", API + ek, { govde: JSON.stringify(d), basliklar: anahtar(k) });
const oku = async () => { const r = await iste("GET", API); delete r.j._program; delete r.j._periodic; return r.j; };
const ayni = (a, b) => JSON.stringify({ ...a, _rev: 0, updatedAt: 0 }) === JSON.stringify({ ...b, _rev: 0, updatedAt: 0 });

/* Gerçek kullanım: çift tıklanmış gibi aç → Edge penceresi gelir, kapatılınca program da kapanır */
async function windowsPencere() {
  const ilkKapi = PORT, p = ac(); let cikti = false; p.on("exit", () => cikti = true);
  const pencere = async () => (await iste("GET", API)).j._program.pencere;
  bak("Edge penceresi açıldı ve programa bağlandı", await bekle(async () => (await pencere()) === 1, 40));
  bak("Pencere adres çubuğu olmadan (--app) açıldı", ps(`(Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -like '*--app=http://127.0.0.1:${PORT}/*' } | Measure-Object).Count`) !== "0");
  bak("Yeniden açılınca aynı kapı", PORT === ilkKapi && await kapiBul() === ilkKapi, PORT);
  const tek = fs.mkdtempSync(path.join(require("os").tmpdir(), "tek")); fs.copyFileSync(path.join(klasor, "Tabanca.exe"), path.join(tek, "Tabanca.exe"));
  const y = spawn(path.join(tek, "Tabanca.exe"), [], { stdio: "ignore" }); acilan.push(y);
  bak("Yanlış yere kopyalanırsa açıklama penceresi çıkıyor", await bekle(() => ps(`(Get-Process -Id ${y.pid}).MainWindowTitle`) === "Tabanca Bağlantı Rehberi", 15)); y.kill();
  const k = await iste("POST", "/__kisayol");
  const l = k.kod === 200 ? ps(`$k=(New-Object -ComObject Shell.Application).Namespace('${path.dirname(k.j.kisayol)}').ParseName('${path.basename(k.j.kisayol)}').GetLink; $s=''; $n=$k.GetIconLocation([ref]$s); $k.Path + '|' + $s + ',' + $n`) : JSON.stringify(k.j);
  const hedef = path.join(klasor, "Tabanca.exe").toLowerCase(), adla = hedef.replace(/^\\\\[\d.]+\\/, "\\\\" + require("os").hostname().toLowerCase() + "\\");
  bak("Masaüstü kısayolu sunucudaki programı (sunucunun adıyla) gösteriyor", k.kod === 200 && [hedef, adla].some(h => l.toLowerCase().startsWith(h + "|")), l);
  console.log("      güvenlik bölgesi: IP ile " + ps(`[Security.Policy.Zone]::CreateFromUrl('${path.join(klasor, "Tabanca.exe")}').SecurityZone`) + ", kısayoldaki yolla " + ps(`[Security.Policy.Zone]::CreateFromUrl('${l.split("|")[0]}').SecurityZone`));
  bak("Exe simgesi (logo) içinde", ps(`Add-Type -AssemblyName System.Drawing; [Drawing.Icon]::ExtractAssociatedIcon('C:\\Windows\\explorer.exe').Width; $v=(Get-Item '${path.join(klasor, "Tabanca.exe")}').VersionInfo; $v.FileDescription`).includes("Tabanca"));
  ps("Get-Process msedge | Where-Object { $_.MainWindowHandle -ne 0 } | ForEach-Object { $_.CloseMainWindow() } | Out-Null"); const t = Date.now();
  bak("Pencere kapatılınca program kapandı", await bekle(() => cikti, 45), Math.round((Date.now() - t) / 1000) + " sn");
}

/* Sayfadan: şifreyle aç, değiştir, hiçbir şeye basmadan kaydedildiğini ve HTML ile bakanın gördüğünü kontrol et */
async function arayuz() {
  const p = ac("--pencere-yok"); PORT = 0; await bekle(async () => PORT = await kapiBul(), 20);
  const dosya = () => JSON.parse(fs.readFileSync(J, "utf8")), temiz = { ...dosya() }; delete temiz.settings;      // şifre 1234'e dönsün
  fs.writeFileSync(J, JSON.stringify({ ...temiz, updatedAt: new Date(Date.now() + 1000).toISOString() }));
  const b = await pw.chromium.launch(WIN ? { channel: "msedge" } : {}), s = await b.newPage(), kutu = [];
  s.on("pageerror", e => kutu.push(e.message)); s.on("dialog", d => { kutu.push(d.message()); d.accept(); });
  await s.goto(`http://127.0.0.1:${PORT}/TABANCA_PIN.html`); await s.waitForFunction(() => PROGRAM);
  console.log("      tarayıcı: " + (WIN ? "Edge " : "Chromium ") + b.version());
  bak("Üstte bağlı klasör yazıyor", (await s.textContent("#folderLine")).includes(src), await s.textContent("#folderLine"));
  await s.click("#lockBtn"); await s.fill("#pwIn", "1234"); await s.click("#pwOk"); await s.waitForSelector("#editBar", { state: "visible" });
  bak("Kaydet düğmesi yok", !(await s.isVisible(".top-actions .btn-add")));
  await s.click('#nav [data-page="pins"]');
  const yaz = async n => { await s.fill('[data-mf="note"], #pgBrand >> nth=0', n); await s.press('[data-mf="note"]', "Tab"); };
  await s.evaluate(() => { const m = db.machines[0]; if (!m.brand) { m.brand = "FIAM"; m.pins = freshPins("FIAM"); m.gunCode = nextGunCode("FIAM", m.id); } ui.machineId = m.id; render(); });
  const t = Date.now(); await yaz("Arayüz denemesi ğüşıöç");
  bak("Değişiklik hiçbir düğmeye basmadan sunucudaki dosyaya yazıldı", await bekle(() => dosya().machines.some(m => m.note === "Arayüz denemesi ğüşıöç"), 10), Date.now() - t + " ms");
  const iz = await (await b.newContext()).newPage(); await iz.goto(require("url").pathToFileURL(path.join(klasor, "TABANCA_PIN.html")).href);
  bak("HTML'i ağ klasöründen doğrudan açan da görüyor", await bekle(() => iz.evaluate(() => db.machines.some(m => m.note === "Arayüz denemesi ğüşıöç")), 5), iz.url().slice(0, 60));
  await yaz("hemen kilitle"); await s.click("#lockBtn");
  bak("Değiştirip hemen Kilitle'ye basınca da kaydedildi", await bekle(() => dosya().machines.some(m => m.note === "hemen kilitle"), 5));
  bak("İzin penceresi, soru ya da hata çıkmadı", kutu.length === 0, kutu.join(" | ") || "yok");
  await b.close(); p.kill();
}

(async () => {
  const p = ac("--pencere-yok", "--kapanma=3"); let bitti = null; p.on("exit", k => bitti = { k, t: Date.now() });
  for (let i = 0; i < 40 && !PORT; i++) { await sleep(300); PORT = await kapiBul(); }
  bak("Program açıldı, kapı " + PORT, !!PORT);
  if (!PORT) process.exit(1);
  // sayfa açıkmış gibi: program kapanmasın
  const canli = http.get({ host: "127.0.0.1", port: PORT, path: "/__canli", headers: { Host: "127.0.0.1:" + PORT }, agent: false }); canli.on("error", () => {});

  // --- sayfa ve dosyalar
  const s = await iste("GET", "/TABANCA_PIN.html");
  bak("Sayfa olduğu gibi geliyor", s.kod === 200 && s.b.equals(fs.readFileSync(path.join(klasor, "TABANCA_PIN.html"))));
  bak("Ana adres de sayfayı açıyor", (await iste("GET", "/")).b.equals(s.b));
  const yasak = ["/../gizli.txt", "/..%2f..%2fgizli.html", "/%2e%2e/%2e%2e/etc/hosts.html", "/src/tabanca_makine_veriler.json", "/src/kaydet.php/x", "/C:/Windows/win.html", "/src/..%5c..%5cx.html"];
  const kodlar = []; for (const y of yasak) kodlar.push((await iste("GET", y)).kod);
  bak("Klasör dışı ve ham veri dosyaları kapalı", kodlar.every(k => k === 404), kodlar.join(","));
  bak("Başka adres adıyla gelen istek reddediliyor", (await iste("GET", API, { basliklar: { Host: "kotu.example" } })).kod === 403);
  bak("Başka siteden kayıt reddediliyor", (await iste("POST", API, { govde: "{}", basliklar: { Origin: "https://kotu.example", ...anahtar("1234") } })).kod === 403);

  // --- okuma: iki dosyadan yeni olan
  const g = await iste("GET", API), ilk = await oku();
  bak("Klasör yolu bildiriliyor", g.j._program.klasor === src, g.j._program.klasor);
  bak("Veri okunuyor", ilk.machines.length > 0, ilk.machines.length + " makine");

  // --- kayıt
  const d1 = JSON.parse(JSON.stringify(ilk)); d1.machines[0].note = 'Deneme "tırnak" \\ ters / <b>&amp;</b> ğüşıöçĞÜŞİÖÇ 🔧\nikinci satır'; d1.bosNesne = {}; d1.bosDizi = []; d1.ondalik = 1.5; d1.yok = null;
  bak("Şifresiz kayıt reddediliyor", (await iste("POST", API, { govde: JSON.stringify(d1) })).kod === 401);
  bak("Yanlış şifre reddediliyor", (await kaydet(d1, "yanlis")).kod === 401);
  bak("Bozuk veri reddediliyor", (await iste("POST", API, { govde: "{bozuk", basliklar: anahtar("1234") })).kod === 400);
  let t0 = Date.now(); const r1 = await kaydet(d1); const sure = Date.now() - t0;
  bak("Kayıt yapıldı", r1.kod === 200 && r1.j.rev === (ilk._rev || 0) + 1, "rev " + r1.j?.rev + ", " + sure + " ms");
  bak("JSON dosyası gönderilenle aynı", ayni(JSON.parse(fs.readFileSync(J, "utf8")), d1));
  bak("veri.js de aynı (HTML'i açanlar görür)", ayni(veriJs(), d1) && veriJs().updatedAt === r1.j.updatedAt);
  bak("Tekrar okununca aynı", ayni(await oku(), d1));
  const c = await kaydet({ ...d1, _rev: ilk._rev || 0 });
  bak("Başkası değiştirdiyse uyarıyor", c.kod === 409 && ayni(c.j.server, d1));
  bak("Zorla kayıt", (await kaydet({ ...d1, _rev: 0 }, "1234", "?force=1")).j.rev === r1.j.rev + 1);

  // --- yedekler
  const yd = path.join(src, "yedek"), yedekler = () => fs.readdirSync(yd).filter(f => /^veri_.*\.json$/.test(f));
  bak("İlk kayıtta yedek alındı, 10 dk içinde ikinciyi almadı", yedekler().length === 1, yedekler().join(","));
  bak("Yedek, önceki halin aynısı", ayni(JSON.parse(fs.readFileSync(path.join(yd, yedekler()[0]), "utf8")), ilk));
  bak("6 aylık kalıcı yedek var", fs.readdirSync(path.join(yd, "6aylik")).length === 1);
  await sleep(1100);
  let son = await oku(); const eksik = { ...son, machines: son.machines.slice(0, 5) };
  await kaydet(eksik);
  bak("Makineler azalınca her zaman yedek alıyor", yedekler().length === 2 && ayni(JSON.parse(fs.readFileSync(path.join(yd, yedekler().sort()[1]), "utf8")), son));
  await kaydet({ ...son, _rev: (await oku())._rev });

  // --- Türkçe harfli şifre
  const sifre = "Şifreğı İ#1 +ö"; son = await oku();
  bak("Şifre değiştirme", (await kaydet({ ...son, settings: { passSalt: "tuz1", passHash: sha("tuz1" + sifre) } })).kod === 200);
  son = await oku();
  bak("Eski şifre artık geçmiyor", (await kaydet(son)).kod === 401);
  bak("Türkçe harfli şifre çalışıyor", (await kaydet(son, sifre)).kod === 200);

  // --- görsel
  const png = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";
  const gr = await iste("POST", API + "?gorsel=1", { govde: JSON.stringify({ name: "Şema 1/../x", data: png }), basliklar: anahtar(sifre) });
  bak("Görsel yükleme", gr.kod === 200 && (await iste("GET", "/src/" + gr.j.path)).h["content-type"] === "image/png", gr.j?.path);

  // --- aynı anda çok kayıt
  son = await oku(); const once = son._rev;
  const cok = await Promise.all(Array.from({ length: 12 }, (_, i) => kaydet({ ...son, sira: i }, sifre, "?force=1")));
  const sonra = JSON.parse(fs.readFileSync(J, "utf8"));
  bak("Aynı anda 12 kayıt: hiçbiri kaybolmadı, dosya sağlam", cok.every(x => x.kod === 200) && sonra._rev === once + 12, "rev " + once + " → " + sonra._rev);
  bak("Artık geçici dosya kalmadı", !fs.readdirSync(src).some(f => f.endsWith(".tmp")));

  // --- biri eski kalmışsa yeni olan açılır (JSON güncel, veri.js eski ve tersi)
  const yeni = { ...sonra, updatedAt: new Date(Date.now() + 60000).toISOString(), isaret: "YENİ" };
  fs.writeFileSync(V, "window.TABANCA_VERI = " + JSON.stringify(yeni) + ";"); bak("veri.js daha yeniyse o açılıyor", (await oku()).isaret === "YENİ");
  fs.writeFileSync(J, JSON.stringify({ ...yeni, updatedAt: new Date(Date.now() + 120000).toISOString(), isaret: "JSON" })); bak("JSON daha yeniyse o açılıyor", (await oku()).isaret === "JSON");
  fs.writeFileSync(V, "window.TABANCA_VERI = {yarım"); bak("veri.js bozuksa JSON açılıyor", (await oku()).isaret === "JSON");
  await kaydet({ ...(await oku()) }, sifre);
  bak("Kayıttan sonra iki dosya yine aynı", ayni(veriJs(), JSON.parse(fs.readFileSync(J, "utf8"))));

  // --- Excel
  for (let i = 0; i < 40 && !(fs.existsSync(X) && !(await iste("GET", API)).j._program.excelAcik && fs.statSync(X).mtimeMs > t0); i++) await sleep(250);
  bak("Excel dosyası yazıldı", fs.existsSync(X) && fs.readFileSync(X).subarray(0, 2).toString() === "PK", fs.existsSync(X) ? fs.statSync(X).size + " bayt" : "yok");
  if (WIN) {     // birinin ekranında açıkken
    const kilit = spawn("powershell", ["-NoProfile", "-Command", `$f=[IO.File]::Open('${X}','Open','ReadWrite','Read'); Start-Sleep 9; $f.Close()`], { stdio: "ignore" });
    await sleep(2500); const m0 = fs.statSync(X).mtimeMs; son = await oku(); const kk = await kaydet({ ...son, excelDeneme: 1 }, sifre); await sleep(4000);
    bak("Excel açıkken kayıt yine yapılıyor", kk.kod === 200 && (await iste("GET", API)).j._program.excelAcik === true && fs.statSync(X).mtimeMs === m0);
    let ok = false; for (let i = 0; i < 60 && !ok; i++) { await sleep(500); ok = fs.statSync(X).mtimeMs > m0 && !(await iste("GET", API)).j._program.excelAcik; }
    bak("Excel kapatılınca güncelleniyor", ok);
  }

  // --- ikinci kez açma
  const p2 = ac("--pencere-yok"); const k2 = await Promise.race([new Promise(r => p2.on("exit", r)), sleep(10000).then(() => "kapanmadı")]);
  bak("İkinci kez açılınca açık olanı kullanıp çıkıyor", k2 === 0, k2);

  // --- kapanma
  bak("Program hâlâ açık (pencere açıkken kapanmıyor)", bitti === null);
  canli.destroy(); await sleep(6000);
  bak("Edge sayfayı uyutursa (bağlantı habersiz kesilirse) program açık kalıyor", bitti === null);
  t0 = Date.now(); await iste("POST", "/__kapandi"); await bekle(() => bitti, 15);
  bak("Pencere kapanınca program da kapanıyor", !!bitti && bitti.k === 0, bitti ? Math.round((bitti.t - t0) / 1000) + " sn" : "açık kaldı");
  if (!bitti) p.kill();

  if (WIN) await windowsPencere();
  if (pw) await arayuz(); else console.log("(playwright yok: arayüz denenmedi)");
  console.log(hata ? `\n${hata} HATA` : "\nHepsi geçti"); process.exit(hata ? 1 : 0);
})().catch(e => { console.log("HATA  beklenmeyen: " + (e.stack || e)); process.exit(1); });
