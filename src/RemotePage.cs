namespace LazyScreen;

/// <summary>Page web servie au telephone (une seule page, sans fichier externe).</summary>
static class RemotePage
{
    public const string Manifest = """
{"name":"LazyScreen","short_name":"LazyScreen","start_url":"/","display":"standalone","background_color":"#1c1d22","theme_color":"#1c1d22","icons":[{"src":"/icon.png","sizes":"256x256","type":"image/png","purpose":"any"}]}
""";

    static byte[] icon;

    /// <summary>Icone 192 px pour l'ecran d'accueil du telephone.</summary>
    public static byte[] IconPng()
    {
        if (icon != null) return icon;
        // l'icone de l'appli (image 256 px de app.ico, integree a l'exe)
        try
        {
            using var s = typeof(RemotePage).Assembly.GetManifestResourceStream("app.ico");
            if (s != null)
            {
                using var br = new BinaryReader(s);
                br.ReadUInt16(); br.ReadUInt16(); int count = br.ReadUInt16();
                for (int i = 0; i < count; i++)
                {
                    int w = br.ReadByte(); br.ReadBytes(7); int len = br.ReadInt32(); int off = br.ReadInt32();
                    if (w != 0) continue; // 0 = 256 px
                    s.Position = off;
                    return icon = br.ReadBytes(len);
                }
            }
        }
        catch { }
        using var bmp = new Bitmap(192, 192);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.FromArgb(28, 29, 34));
            using var path = Theme.Rounded(new RectangleF(16, 16, 160, 160), 36);
            using var brush = new SolidBrush(Theme.Accent);
            g.FillPath(brush, path);
            using var f = Theme.IconFont(96);
            var sz = g.MeasureString(Theme.GMonitor, f);
            g.DrawString(Theme.GMonitor, f, Brushes.White, (192 - sz.Width) / 2 + 2, (192 - sz.Height) / 2 + 4);
        }
        using var ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return icon = ms.ToArray();
    }

    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
<meta name="theme-color" content="#1c1d22">
<meta name="referrer" content="no-referrer">
<link rel="manifest" href="/manifest.webmanifest">
<link rel="icon" href="/icon.png">
<link rel="apple-touch-icon" href="/icon.png">
<title>LazyScreen</title>
<style>
:root{--bg:#1c1d22;--surface:#282a31;--hover:#343740;--border:#3a3d46;--accent:#4c8dff;--tint:#263656;--text:#eceef3;--dim:#969ca8;--off:#5f646e;--danger:#e8544c;--dtint:#4e2628}
*{box-sizing:border-box;-webkit-tap-highlight-color:transparent}
body{margin:0;background:var(--bg);color:var(--text);font:16px/1.35 system-ui,-apple-system,"Segoe UI",Roboto,sans-serif;padding:max(14px,env(safe-area-inset-top)) 14px 40px}
header{display:flex;align-items:center;gap:10px;margin:2px 2px 14px}
header .logo{width:34px;height:34px;border-radius:9px;display:block}
header h1{font-size:20px;margin:0;font-weight:600}
header .pc{color:var(--dim);font-size:13px}
.dot{margin-left:auto;width:10px;height:10px;border-radius:50%;background:var(--off)}
.dot.ok{background:#3fb950}
details{margin:0 0 14px}
summary{list-style:none;cursor:pointer;color:var(--dim);font-size:12.5px;font-weight:600;letter-spacing:.06em;padding:6px 2px 8px;display:flex;align-items:center;gap:8px;user-select:none}
summary::-webkit-details-marker{display:none}
summary:before{content:"";width:7px;height:7px;border-right:2px solid var(--dim);border-bottom:2px solid var(--dim);transform:rotate(45deg);margin:0 3px 3px 2px;transition:transform .15s}
details:not([open]) summary:before{transform:rotate(-45deg);margin-bottom:0}
.card{background:var(--surface);border-radius:14px;padding:12px;margin-bottom:8px;display:flex;align-items:center;gap:10px;border:1px solid transparent}
.card.offc{background:#212228}
.card .info{flex:1;min-width:0}
.name{font-weight:600;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.sub{color:var(--dim);font-size:13px}
.num{color:var(--accent);font-size:12px;font-weight:600;margin-right:4px}
button{font:inherit;color:var(--text);background:var(--surface);border:1px solid var(--border);border-radius:12px;padding:12px 14px;min-height:48px;cursor:pointer;transition:background .1s}
button:active{background:var(--hover)}
button.on{background:var(--tint);border-color:var(--accent);font-weight:600}
button.accent{background:var(--accent);border-color:var(--accent);font-weight:600}
button.danger{background:var(--dtint);border-color:#6e3433}
button:disabled{opacity:.45}
button.on:disabled{opacity:1;color:var(--text)}
.card button{min-width:86px;padding:10px 12px;font-size:14px}
.grid{display:grid;grid-template-columns:1fr 1fr;gap:8px}
.grid3{display:grid;grid-template-columns:repeat(3,1fr);gap:8px}
.grid button,.grid3 button,.list button{width:100%;text-align:left}
.grid3 button{text-align:center;font-size:14px;padding:10px 6px}
.list{display:flex;flex-direction:column;gap:8px}
label.sel{display:flex;flex-direction:column;gap:6px;color:var(--dim);font-size:13px}
select{font:inherit;color:var(--text);background:var(--surface);border:1px solid var(--border);border-radius:12px;padding:12px;min-height:48px;width:100%}
.mt{margin-top:8px}
.big{width:100%;padding:16px;font-size:17px}
.msg{background:var(--surface);border-radius:16px;padding:22px 18px;text-align:center;margin-top:30px}
.msg h2{margin:0 0 8px;font-size:20px}
.msg p{color:var(--dim);margin:6px 0}
.spinner{width:34px;height:34px;border:3px solid var(--border);border-top-color:var(--accent);border-radius:50%;margin:8px auto 14px;animation:spin 1s linear infinite}
@keyframes spin{to{transform:rotate(360deg)}}
#toast{position:fixed;left:14px;right:14px;bottom:max(16px,env(safe-area-inset-bottom));background:var(--danger);color:#fff;padding:12px 14px;border-radius:12px;display:none;font-size:15px}
body.busy main{opacity:.6;pointer-events:none}
.foot{text-align:center;margin-top:18px}
.keep{position:sticky;top:8px;z-index:5;background:#2b3550;border:1px solid var(--accent);border-radius:16px;padding:14px;margin-bottom:14px;box-shadow:0 6px 20px rgba(0,0,0,.4)}
.keep h3{margin:0 0 4px;font-size:17px}.keep p{margin:0 0 10px;color:var(--dim);font-size:14px}
.keep .bar{height:4px;background:var(--accent);border-radius:2px;margin:-4px 0 12px;transition:width 1s linear}
.pcwait{position:sticky;top:8px;z-index:6;background:var(--dtint);border:1px solid var(--danger);border-radius:16px;padding:14px;margin-bottom:14px;box-shadow:0 6px 20px rgba(0,0,0,.4)}
.pcwait h3{margin:0 0 10px;font-size:17px}
button.armed{background:var(--danger);border-color:var(--danger);color:#fff;font-weight:600;line-height:1.2}
button.armed .hint{display:block;font-size:12px;font-weight:400;opacity:.9;margin-top:2px}
.link{background:none;border:none;color:var(--dim);text-decoration:underline;font-size:13px;min-height:auto;padding:6px}
</style>
</head>
<body>
<header>
  <img class="logo" src="/icon.png" alt="">
  <div><h1>LazyScreen</h1><div class="pc" id="pc"></div></div>
  <div class="dot" id="dot"></div>
</header>
<div id="view"></div>
<div id="toast"></div>
<script>
"use strict";
// ---------------------------------------------------------------- SHA-256 / HMAC (crypto.subtle n'existe pas en http sur le reseau local)
const K=[],H0=[];
(function(){let n=2,c=0;const f=x=>((x-Math.floor(x))*4294967296)|0;
 while(c<64){let p=true;for(let d=2;d*d<=n;d++)if(n%d===0){p=false;break}
  if(p){if(c<8)H0[c]=f(Math.pow(n,1/2));K[c]=f(Math.pow(n,1/3));c++}n++}})();
function sha256(m){const l=m.length,bl=((l+9+63)>>6)<<6,b=new Uint8Array(bl);b.set(m);b[l]=0x80;
 const dv=new DataView(b.buffer);dv.setUint32(bl-4,(l*8)>>>0);dv.setUint32(bl-8,Math.floor(l/536870912));
 let h=H0.slice();const w=new Int32Array(64);
 for(let o=0;o<bl;o+=64){for(let i=0;i<16;i++)w[i]=dv.getInt32(o+i*4);
  for(let i=16;i<64;i++){const x=w[i-15],y=w[i-2];
   const s0=((x>>>7)|(x<<25))^((x>>>18)|(x<<14))^(x>>>3),s1=((y>>>17)|(y<<15))^((y>>>19)|(y<<13))^(y>>>10);
   w[i]=(w[i-16]+s0+w[i-7]+s1)|0}
  let[a,bb,c,d,e,f,g,hh]=h;
  for(let i=0;i<64;i++){const S1=((e>>>6)|(e<<26))^((e>>>11)|(e<<21))^((e>>>25)|(e<<7)),ch=(e&f)^(~e&g),t1=(hh+S1+ch+K[i]+w[i])|0;
   const S0=((a>>>2)|(a<<30))^((a>>>13)|(a<<19))^((a>>>22)|(a<<10)),mj=(a&bb)^(a&c)^(bb&c),t2=(S0+mj)|0;
   hh=g;g=f;f=e;e=(d+t1)|0;d=c;c=bb;bb=a;a=(t1+t2)|0}
  h=[(h[0]+a)|0,(h[1]+bb)|0,(h[2]+c)|0,(h[3]+d)|0,(h[4]+e)|0,(h[5]+f)|0,(h[6]+g)|0,(h[7]+hh)|0]}
 const out=new Uint8Array(32),od=new DataView(out.buffer);h.forEach((v,i)=>od.setInt32(i*4,v));return out}
function hmac(key,msg){let k=key.length>64?sha256(key):key;const p=new Uint8Array(64);p.set(k);
 const ip=new Uint8Array(64+msg.length),op=new Uint8Array(64+32);
 for(let i=0;i<64;i++){ip[i]=p[i]^0x36;op[i]=p[i]^0x5c}ip.set(msg,64);op.set(sha256(ip),64);return sha256(op)}
const hex=b=>Array.from(b,x=>x.toString(16).padStart(2,"0")).join("");
const utf8=s=>new TextEncoder().encode(s);
function b64url(s){s=s.replace(/-/g,"+").replace(/_/g,"/");while(s.length%4)s+="=";const r=atob(s);return Uint8Array.from(r,c=>c.charCodeAt(0))}

// ---------------------------------------------------------------- textes
const T={
 en:{screens:"SCREENS",profiles:"PROFILES",sound:"SOUND OUTPUT",power:"POWER",main:"Main",off:"Turn off",on:"Turn on",isOff:"Off",
  allOn:"Turn all screens on",plan:"Power plan",mode:"Power mode",screenOff:"Turn off screens after",sleep:"Put the PC to sleep after",
  pairTitle:"Not connected",pairText:"On your PC, open LazyScreen → ⚙ Settings → Phone remote, then scan the QR code with this phone.",
  waitTitle:"Confirm on your PC",waitText:"Click \"Allow\" in the window that just opened on your PC.",
  refusedTitle:"Connection refused",refusedText:"The PC refused this phone, or the QR code expired. Show a new QR code on the PC and scan it again.",
  lostTitle:"PC unreachable",lostText:"Check that the PC is on, that LazyScreen is running and that this phone is on the same Wi-Fi.",
  retry:"Try again",keepQ:"Keep these settings?",keepT:"If you do nothing, the previous settings come back in {0} s.",keep:"Keep",revert:"Go back",forget:"Forget this PC",forgetQ:"Disconnect this phone from the PC? You will need to scan a new QR code.",noProfiles:"No profiles yet.",pc:"PC",again:"Tap again to confirm",cancel:"Cancel"},
 fr:{screens:"ÉCRANS",profiles:"PROFILS",sound:"SORTIE SON",power:"ÉNERGIE",main:"Principal",off:"Couper",on:"Allumer",isOff:"Éteint",
  allOn:"Rallumer tous les écrans",plan:"Mode de gestion",mode:"Mode d'alimentation",screenOff:"Éteindre les écrans après",sleep:"Mettre en veille après",
  pairTitle:"Non connecté",pairText:"Sur le PC, ouvrez LazyScreen → ⚙ Réglages → Télécommande téléphone, puis scannez le QR code avec ce téléphone.",
  waitTitle:"Confirmez sur le PC",waitText:"Cliquez sur « Autoriser » dans la fenêtre qui vient de s'ouvrir sur le PC.",
  refusedTitle:"Connexion refusée",refusedText:"Le PC a refusé ce téléphone, ou le QR code a expiré. Affichez un nouveau QR code sur le PC et scannez-le.",
  lostTitle:"PC injoignable",lostText:"Vérifiez que le PC est allumé, que LazyScreen tourne et que ce téléphone est sur le même Wi-Fi.",
  retry:"Réessayer",keepQ:"Garder cette configuration ?",keepT:"Sans réponse, l'ancienne configuration revient dans {0} s.",keep:"Garder",revert:"Annuler",forget:"Oublier ce PC",forgetQ:"Déconnecter ce téléphone du PC ? Il faudra scanner un nouveau QR code.",noProfiles:"Aucun profil.",pc:"PC",again:"Appuyez encore pour confirmer",cancel:"Annuler"},
 es:{screens:"PANTALLAS",profiles:"PERFILES",sound:"SALIDA DE SONIDO",power:"ENERGÍA",main:"Principal",off:"Apagar",on:"Encender",isOff:"Apagada",
  allOn:"Encender todas las pantallas",plan:"Plan de energía",mode:"Modo de energía",screenOff:"Apagar las pantallas después de",sleep:"Suspender el PC después de",
  pairTitle:"No conectado",pairText:"En el PC, abre LazyScreen → ⚙ Ajustes → Control remoto del teléfono y escanea el código QR con este teléfono.",
  waitTitle:"Confirma en el PC",waitText:"Haz clic en «Permitir» en la ventana que acaba de abrirse en el PC.",
  refusedTitle:"Conexión rechazada",refusedText:"El PC rechazó este teléfono o el código QR caducó. Muestra un nuevo código QR en el PC y vuelve a escanearlo.",
  lostTitle:"PC inaccesible",lostText:"Comprueba que el PC está encendido, que LazyScreen se está ejecutando y que este teléfono está en la misma red Wi-Fi.",
  retry:"Reintentar",keepQ:"¿Mantener esta configuración?",keepT:"Si no haces nada, la configuración anterior vuelve en {0} s.",keep:"Mantener",revert:"Revertir",forget:"Olvidar este PC",forgetQ:"¿Desconectar este teléfono del PC? Tendrás que escanear un nuevo código QR.",noProfiles:"Aún no hay perfiles.",pc:"PC",again:"Toca otra vez para confirmar",cancel:"Cancelar"},
 de:{screens:"BILDSCHIRME",profiles:"PROFILE",sound:"AUDIOAUSGABE",power:"ENERGIE",main:"Haupt",off:"Aus",on:"Ein",isOff:"Aus",
  allOn:"Alle Bildschirme einschalten",plan:"Energiesparplan",mode:"Energiemodus",screenOff:"Bildschirme ausschalten nach",sleep:"PC in den Energiesparmodus nach",
  pairTitle:"Nicht verbunden",pairText:"Öffne auf dem PC LazyScreen → ⚙ Einstellungen → Handy-Fernbedienung und scanne dann den QR-Code mit diesem Handy.",
  waitTitle:"Am PC bestätigen",waitText:"Klicke im gerade geöffneten Fenster auf dem PC auf „Erlauben“.",
  refusedTitle:"Verbindung abgelehnt",refusedText:"Der PC hat dieses Handy abgelehnt oder der QR-Code ist abgelaufen. Zeige einen neuen QR-Code am PC an und scanne ihn erneut.",
  lostTitle:"PC nicht erreichbar",lostText:"Prüfe, ob der PC an ist, LazyScreen läuft und dieses Handy im selben WLAN ist.",
  retry:"Erneut versuchen",keepQ:"Diese Einstellungen behalten?",keepT:"Ohne Antwort kehren die vorherigen Einstellungen in {0} s zurück.",keep:"Behalten",revert:"Zurück",forget:"Diesen PC vergessen",forgetQ:"Dieses Handy vom PC trennen? Du musst dann einen neuen QR-Code scannen.",noProfiles:"Noch keine Profile.",pc:"PC",again:"Zum Bestätigen erneut tippen",cancel:"Abbrechen"},
 "pt-BR":{screens:"TELAS",profiles:"PERFIS",sound:"SAÍDA DE SOM",power:"ENERGIA",main:"Principal",off:"Desligar",on:"Ligar",isOff:"Desligada",
  allOn:"Ligar todas as telas",plan:"Plano de energia",mode:"Modo de energia",screenOff:"Desligar as telas depois de",sleep:"Suspender o PC depois de",
  pairTitle:"Não conectado",pairText:"No PC, abra o LazyScreen → ⚙ Configurações → Controle remoto pelo celular e escaneie o QR code com este celular.",
  waitTitle:"Confirme no PC",waitText:"Clique em “Permitir” na janela que acabou de abrir no PC.",
  refusedTitle:"Conexão recusada",refusedText:"O PC recusou este celular ou o QR code expirou. Mostre um novo QR code no PC e escaneie de novo.",
  lostTitle:"PC inacessível",lostText:"Verifique se o PC está ligado, se o LazyScreen está rodando e se este celular está na mesma rede Wi-Fi.",
  retry:"Tentar de novo",keepQ:"Manter estas configurações?",keepT:"Se você não fizer nada, as configurações anteriores voltam em {0} s.",keep:"Manter",revert:"Reverter",forget:"Esquecer este PC",forgetQ:"Desconectar este celular do PC? Você vai precisar escanear um novo QR code.",noProfiles:"Nenhum perfil ainda.",pc:"PC",again:"Toque de novo para confirmar",cancel:"Cancelar"},
 "zh-Hans":{screens:"屏幕",profiles:"配置",sound:"声音输出",power:"电源",main:"主屏",off:"关闭",on:"开启",isOff:"已关闭",
  allOn:"开启所有屏幕",plan:"电源计划",mode:"电源模式",screenOff:"在此时间后关闭屏幕",sleep:"在此时间后让电脑睡眠",
  pairTitle:"未连接",pairText:"在电脑上打开 LazyScreen → ⚙ 设置 → 手机遥控，然后用这部手机扫描二维码。",
  waitTitle:"请在电脑上确认",waitText:"在电脑上刚打开的窗口中点击“允许”。",
  refusedTitle:"连接被拒绝",refusedText:"电脑拒绝了这部手机，或二维码已过期。请在电脑上显示新的二维码并重新扫描。",
  lostTitle:"无法连接电脑",lostText:"请检查电脑已开机、LazyScreen 正在运行，并且这部手机连接的是同一个 Wi-Fi。",
  retry:"重试",keepQ:"保留这些设置？",keepT:"如果不操作，之前的设置将在 {0} 秒后恢复。",keep:"保留",revert:"还原",forget:"忘记这台电脑",forgetQ:"要断开这部手机与电脑的连接吗？之后需要重新扫描二维码。",noProfiles:"还没有配置。",pc:"电脑",again:"再点一次以确认",cancel:"取消"},
 ru:{screens:"ЭКРАНЫ",profiles:"ПРОФИЛИ",sound:"ВЫВОД ЗВУКА",power:"ПИТАНИЕ",main:"Основной",off:"Выключить",on:"Включить",isOff:"Выключен",
  allOn:"Включить все экраны",plan:"Схема питания",mode:"Режим питания",screenOff:"Отключать экраны через",sleep:"Переводить ПК в сон через",
  pairTitle:"Не подключено",pairText:"На ПК откройте LazyScreen → ⚙ Настройки → Пульт на телефоне и отсканируйте QR-код этим телефоном.",
  waitTitle:"Подтвердите на ПК",waitText:"Нажмите «Разрешить» в окне, которое только что открылось на ПК.",
  refusedTitle:"Подключение отклонено",refusedText:"ПК отклонил этот телефон или срок QR-кода истёк. Покажите новый QR-код на ПК и отсканируйте его снова.",
  lostTitle:"ПК недоступен",lostText:"Проверьте, что ПК включён, LazyScreen запущена, а телефон в той же сети Wi-Fi.",
  retry:"Повторить",keepQ:"Сохранить эти параметры?",keepT:"Если ничего не делать, прежние параметры вернутся через {0} с.",keep:"Сохранить",revert:"Вернуть",forget:"Забыть этот ПК",forgetQ:"Отключить этот телефон от ПК? Потребуется снова отсканировать QR-код.",noProfiles:"Профилей пока нет.",pc:"ПК",again:"Нажмите ещё раз для подтверждения",cancel:"Отмена"},
 ja:{screens:"画面",profiles:"プロファイル",sound:"サウンド出力",power:"電源",main:"メイン",off:"オフ",on:"オン",isOff:"オフ",
  allOn:"すべての画面をオン",plan:"電源プラン",mode:"電源モード",screenOff:"画面をオフにするまでの時間",sleep:"PC をスリープするまでの時間",
  pairTitle:"未接続",pairText:"PC で LazyScreen → ⚙ 設定 → スマホリモコン を開き、このスマホで QR コードを読み取ってください。",
  waitTitle:"PC で確認してください",waitText:"PC で開いたウィンドウの「許可」をクリックしてください。",
  refusedTitle:"接続が拒否されました",refusedText:"PC がこのスマホを拒否したか、QR コードの期限が切れました。PC に新しい QR コードを表示して、もう一度読み取ってください。",
  lostTitle:"PC に接続できません",lostText:"PC の電源が入っているか、LazyScreen が起動しているか、このスマホが同じ Wi-Fi に接続しているか確認してください。",
  retry:"再試行",keepQ:"この設定を保持しますか？",keepT:"何もしなければ、{0} 秒後に元の設定に戻ります。",keep:"保持",revert:"元に戻す",forget:"この PC を削除",forgetQ:"このスマホと PC の接続を解除しますか？もう一度 QR コードを読み取る必要があります。",noProfiles:"プロファイルはまだありません。",pc:"PC",again:"もう一度タップして確定",cancel:"キャンセル"}};
const pickLang=l=>{l=String(l||"en").toLowerCase();for(const c of ["fr","es","de","ru","ja"])if(l.startsWith(c))return c;
 if(l.startsWith("pt"))return "pt-BR";if(l.startsWith("zh"))return "zh-Hans";return T[l]?l:"en"};
let lang=T[localStorage.getItem("sp_lang")]?localStorage.getItem("sp_lang"):pickLang(navigator.language);
const t=k=>(T[lang]&&T[lang][k])||T.en[k];
const esc=s=>String(s??"").replace(/[&<>"']/g,c=>({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c]));

// ---------------------------------------------------------------- connexion signee
let armed=null;
let dev=localStorage.getItem("sp_id"),key=localStorage.getItem("sp_key"),offset=0,state=null,busy=false;
async function api(path,obj){
 const body=JSON.stringify(obj||{}),ts=String(Date.now()+offset),nonce=hex(crypto.getRandomValues(new Uint8Array(16)));
 const sig=hex(hmac(b64url(key),utf8("POST\n"+path+"\n"+ts+"\n"+nonce+"\n"+body)));
 const r=await fetch(path,{method:"POST",headers:{"Content-Type":"application/json","X-Dev":dev,"X-Ts":ts,"X-Nonce":nonce,"X-Sig":sig},body,cache:"no-store"});
 const now=+r.headers.get("X-Now");if(now)offset=now-Date.now();
 let data=null;try{data=await r.json()}catch(e){}
 return{status:r.status,data}}

function message(title,text,spinner,buttons){
 document.getElementById("dot").className="dot";
 document.getElementById("view").innerHTML=`<div class="msg">${spinner?'<div class="spinner"></div>':""}<h2>${esc(title)}</h2><p>${esc(text)}</p>${buttons||""}</div>`}

function deviceName(){const ua=navigator.userAgent;
 let m=ua.match(/Android [\d.]+; ([^;)]+)/);let model=m&&m[1]!=="K"?m[1].trim():"";
 const os=/Android/.test(ua)?"Android":/iPhone|iPad/.test(ua)?"iPhone":"Phone";
 const br=/SamsungBrowser/.test(ua)?"Samsung Internet":/Firefox/.test(ua)?"Firefox":/Edg/.test(ua)?"Edge":/Chrome/.test(ua)?"Chrome":/Safari/.test(ua)?"Safari":"";
 return (model||os)+(br?" ("+br+")":"")}

async function pair(){
 message(t("waitTitle"),t("waitText"),true);
 try{const r=await api("/api/pair",{name:deviceName()});
  if(r.status===200){refresh();return}
 }catch(e){}
 forget(false);message(t("refusedTitle"),t("refusedText"))}

function forget(ask){if(ask&&!confirm(t("forgetQ")))return;localStorage.removeItem("sp_id");localStorage.removeItem("sp_key");dev=key=null;state=null;
 if(ask)message(t("pairTitle"),t("pairText"))}

async function refresh(){
 if(!dev||!key){message(t("pairTitle"),t("pairText"));return}
 try{const r=await api("/api/state");
  if(r.status===401){forget(false);message(t("pairTitle"),t("pairText"));return}
  if(r.status===200&&r.data){show(r.data);if(r.data.error)toast(r.data.error);return}
 }catch(e){}
 if(!state)message(t("lostTitle"),t("lostText"),false,`<button class="accent mt" onclick="refresh()">${esc(t("retry"))}</button>`);
 else document.getElementById("dot").className="dot"}

async function act(o){
 if(busy)return;busy=true;document.body.classList.add("busy");
 try{const r=await api("/api/action",o);
  if(r.status===401){forget(false);message(t("pairTitle"),t("pairText"));return}
  if(r.data){show(r.data);if(r.data.error)toast(r.data.error)}
 }catch(e){toast(t("lostTitle"))}
 finally{busy=false;document.body.classList.remove("busy")}}

function toast(s){const e=document.getElementById("toast");e.textContent=s;e.style.display="block";clearTimeout(toast.h);toast.h=setTimeout(()=>e.style.display="none",4000)}

// ---------------------------------------------------------------- affichage
const openSecs=JSON.parse(localStorage.getItem("sp_closed")||"[]");
function sec(id,title,html){return `<details data-s="${id}" ${openSecs.includes(id)?"":"open"}><summary>${esc(title)}</summary>${html}</details>`}

function pcWarn(id){const x=state&&state.pcPower&&state.pcPower.actions.find(x=>x.id===id);return !!(x&&x.warn)}

function show(s){
 state=s;
 if(s.lang&&s.lang!==lang){lang=s.lang;localStorage.setItem("sp_lang",lang);document.documentElement.lang=lang}
 document.getElementById("pc").textContent=s.pc||"";
 document.getElementById("dot").className="dot ok";
 const active=s.monitors.filter(m=>m.active).length;
 let h="";
 clearInterval(show.cd);
 if(s.pending){
  let left=s.pending.seconds;const total=Math.max(left,1);
  h+=`<div class="keep"><h3>${esc(t("keepQ"))}</h3><p id="keepT">${esc(t("keepT").replace("{0}",left))}</p><div class="bar" id="keepBar" style="width:100%"></div>
   <div class="grid"><button class="accent" data-a="keep">✓ ${esc(t("keep"))}</button><button data-a="revert">↶ ${esc(t("revert"))}</button></div></div>`;
  show.cd=setInterval(()=>{left--;const e=document.getElementById("keepT"),b=document.getElementById("keepBar");
   if(e)e.textContent=t("keepT").replace("{0}",Math.max(0,left));if(b)b.style.width=Math.max(0,left/total*100)+"%";
   if(left<=0){clearInterval(show.cd);setTimeout(refresh,800)}},1000);
  requestAnimationFrame(()=>{const b=document.getElementById("keepBar");if(b)b.style.width=Math.max(0,(left-1)/total*100)+"%"});
 }
 const pp=s.pcPower&&s.pcPower.pending;clearInterval(show.pcd);
 if(pp){let left=pp.seconds;
  h+=`<div class="pcwait"><h3 id="pcT">${esc(pp.text.replace("{0}",left))}</h3><button class="accent big" data-a="pcCancel">↶ ${esc(t("cancel"))}</button></div>`;
  show.pcd=setInterval(()=>{left--;const e=document.getElementById("pcT");if(e)e.textContent=pp.text.replace("{0}",Math.max(0,left));
   if(left<=0){clearInterval(show.pcd);setTimeout(refresh,1500)}},1000)}
 const hid=s.hidden||[],S={};
 if(!hid.includes("screens"))S.screens=sec("screens",t("screens"),s.monitors.map(m=>`
  <div class="card ${m.active?"":"offc"}" style="${m.primary?"border-color:#46629a":""}">
   <div class="info"><div class="name"><span class="num">${m.number}</span>${esc(m.name)}</div><div class="sub">${esc(m.active?m.mode:t("isOff"))}</div></div>
   ${m.active?`<button class="${m.primary?"on":""}" ${m.primary?"disabled":""} data-a="primary" data-key="${esc(m.key)}">★ ${esc(t("main"))}</button>`:""}
   <button class="${m.active?"danger":"accent"}" ${m.active&&active<=1?"disabled":""} data-a="toggle" data-key="${esc(m.key)}">${esc(m.active?t("off"):t("on"))}</button>
  </div>`).join("")+(active<s.monitors.length?`<button class="accent big mt" data-a="allOn">${esc(t("allOn"))}</button>`:""));
 if(!hid.includes("profiles"))S.profiles=sec("profiles",t("profiles"),s.profiles.length?`<div class="grid">${s.profiles.map(p=>`<button class="${p.current?"on":""}" data-a="profile" data-i="${p.i}">▶ ${esc(p.name)}</button>`).join("")}</div>`:`<div class="sub">${esc(t("noProfiles"))}</div>`);
 if(s.audio&&s.audio.length&&!hid.includes("sound"))S.sound=sec("sound",t("sound"),`<div class="list">${s.audio.map(a=>`<button class="${a.on?"on":""}" ${a.on?"disabled":""} data-a="audio" data-id="${esc(a.id)}">${a.on?"🔊 ":""}${esc(a.name)}</button>`).join("")}</div>`);
 if(s.power&&!hid.includes("power")){const p=s.power;
  let ph=`<div class="sub" style="margin:0 2px 6px">${esc(t("plan"))}</div><div class="grid3">${p.plans.map(x=>`<button class="${x.on?"on":""}" ${x.on?"disabled":""} data-a="plan" data-id="${esc(x.id)}">${esc(x.name)}</button>`).join("")}</div>`;
  if(p.modes)ph+=`<div class="sub" style="margin:12px 2px 6px">${esc(t("mode"))}</div><div class="grid3">${p.modes.map(x=>`<button class="${x.on?"on":""}" ${x.on?"disabled":""} data-a="mode" data-id="${esc(x.id)}">${esc(x.name)}</button>`).join("")}</div>`;
  const opts=v=>p.timeouts.map(o=>`<option value="${o.s}" ${o.s===v?"selected":""}>${esc(o.name)}</option>`).join("")+(p.timeouts.some(o=>o.s===v)?"":`<option selected>${v<0?"?":Math.round(v/60)+" min"}</option>`);
  ph+=`<div class="grid mt" style="margin-top:12px"><label class="sel">${esc(t("screenOff"))}<select data-a="screenOff">${opts(p.screenOff)}</select></label><label class="sel">${esc(t("sleep"))}<select data-a="sleep">${opts(p.sleep)}</select></label></div>`;
  S.power=sec("power",t("power"),ph)}
 (s.order||["profiles","screens","sound","power"]).forEach(k=>{if(S[k])h+=S[k]});
 if(s.pcPower){const ar=armed&&Date.now()<armed.until?armed.id:null;
  h+=sec("pc",t("pc"),`<div class="grid">${s.pcPower.actions.map(x=>`<button class="${ar===x.id?"armed":""}" data-a="pc" data-id="${esc(x.id)}">${ar===x.id?`${esc(x.name)} ?<span class="hint">${esc((x.warn?x.warn+" ":"")+t("again"))}</span>`:esc(x.name)}</button>`).join("")}</div>`)}
 h+=`<div class="foot"><button class="link" id="forget">${esc(t("forget"))}</button></div>`;
 const v=document.getElementById("view");v.innerHTML=h;
 document.getElementById("forget").onclick=()=>forget(true);
 v.querySelectorAll("details").forEach(d=>d.addEventListener("toggle",()=>{const id=d.dataset.s,i=openSecs.indexOf(id);
  if(d.open&&i>=0)openSecs.splice(i,1);else if(!d.open&&i<0)openSecs.push(id);localStorage.setItem("sp_closed",JSON.stringify(openSecs))}));
 v.querySelectorAll("button[data-a]").forEach(b=>b.onclick=()=>{const o={a:b.dataset.a};
  if(b.dataset.key)o.key=b.dataset.key;if(b.dataset.id)o.id=b.dataset.id;if(b.dataset.i)o.i=+b.dataset.i;
  if(o.a==="pc"&&o.id!=="lock"&&!(armed&&armed.id===o.id&&Date.now()<armed.until)){ // second appui obligatoire
   const w=pcWarn(o.id),ms=w?8000:3000;armed={id:o.id,warned:w,until:Date.now()+ms};show(state);clearTimeout(show.arm);show.arm=setTimeout(()=>{armed=null;if(state)show(state)},ms);return}
  if(o.a==="pc"){if(armed&&armed.warned)o.force=true;armed=null;clearTimeout(show.arm)}
  act(o)});
 v.querySelectorAll("select[data-a]").forEach(s=>s.onchange=()=>act({a:s.dataset.a,s:+s.value}))}

// ---------------------------------------------------------------- demarrage
(function(){
 const h=new URLSearchParams(location.hash.slice(1));
 if(h.get("i")&&h.get("k")){dev=h.get("i");key=h.get("k");localStorage.setItem("sp_id",dev);localStorage.setItem("sp_key",key);
  history.replaceState(null,"",location.pathname);pair()}
 else refresh();
 setInterval(()=>{if(document.visibilityState==="visible"&&!busy&&state)refresh()},4000);
 document.addEventListener("visibilitychange",()=>{if(document.visibilityState==="visible"&&state)refresh()});
})();
</script>
</body>
</html>
""";
}
