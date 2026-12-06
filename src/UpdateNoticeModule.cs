using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PackDoTio
{
    // Aviso de atualizacao (local, NUNCA no chat):
    // - consulta a release mais nova no GitHub (1x por dia, em segundo plano)
    // - so mostra se a tag for MAIOR que a versao instalada
    // - painel no canto superior direito: clicar baixa o instalador novo
    // - nao envia nada para o servidor do jogo
    public static class UpdateNoticeModule
    {
        public const string VERSAO_MOD = "3.3";
        private const string API = "https://api.github.com/repos/gmatiasfriske/pack-do-tio/releases/latest";
        private const string LINK = "https://github.com/gmatiasfriske/pack-do-tio/releases/latest";
        private const string CACHE_NOME = "pack-do-tio-update.txt";

        private static ManualLogSource log;
        private static string caminhoCache = null;
        private static bool threadIniciada = false;

        private static string tagPendente = null;
        private static string urlPendente = null;
        private static string assetUrlPendente = null;
        private static string assetNomePendente = null;
        private static string assetDigestPendente = null;

        private static GameObject avisoGo;
        private static TextMeshProUGUI avisoTexto;
        private static string urlAviso = null;
        private static string assetUrl = null;
        private static string assetNome = null;
        private static string assetDigest = null;
        private static string textoAtual = "";

        private static volatile bool baixando = false;
        private static volatile bool baixado = false;
        private static volatile bool erroDownload = false;
        private static string caminhoBaixado = null;
        private static string erroMsg = null;

        private static void Dbg(string s) { log?.LogInfo("[Update] " + s); }

        public static bool AvisoAtivo
        {
            get { try { return avisoGo != null && avisoGo.activeSelf; } catch { return false; } }
        }

        internal static void Init(ManualLogSource logger)
        {
            log = logger;
            Dbg("modulo carregado (versao " + VERSAO_MOD + ")");
            caminhoCache = CaminhoCache();
            try
            {
                var cache = LerCache();
                long agora = DateTime.UtcNow.Ticks;
                bool expirado = cache == null || (agora - cache.LastCheckTicks) > TimeSpan.TicksPerDay;
                if (!expirado)
                {
                    if (NovaVersao(cache.LatestTag) && !MesmaTag(cache.NotifiedTag, cache.LatestTag))
                        PrepararAviso(cache.LatestTag, cache.Url, cache.AssetUrl, cache.AssetName, cache.AssetDigest);
                    return;
                }
            }
            catch { }

            if (threadIniciada) return;
            threadIniciada = true;
            var t = new Thread(Consultar) { IsBackground = true };
            t.Start();
        }

        private class Cache
        {
            public long LastCheckTicks;
            public string LatestTag = "";
            public string NotifiedTag = "";
            public string Url = LINK;
            public string AssetUrl = "";
            public string AssetName = "";
            public string AssetDigest = "";
        }

        private static string CaminhoCache()
        {
            try
            {
                string jogo = Directory.GetParent(UnityEngine.Application.dataPath).FullName;
                return Path.Combine(jogo, "BepInEx", "config", CACHE_NOME);
            }
            catch { return null; }
        }

        private static Cache LerCache()
        {
            try
            {
                string p = caminhoCache;
                if (p == null || !File.Exists(p)) return null;
                var l = File.ReadAllLines(p);
                if (l.Length < 2) return null;
                var c = new Cache
                {
                    LatestTag = l[0].Trim(),
                    Url = l.Length > 1 && l[1].Trim().Length > 0 ? l[1].Trim() : LINK,
                    AssetUrl = l.Length > 4 ? l[4].Trim() : "",
                    AssetName = l.Length > 5 ? l[5].Trim() : "",
                    AssetDigest = l.Length > 6 ? l[6].Trim() : ""
                };
                long ticks;
                if (l.Length > 2 && long.TryParse(l[2].Trim(), out ticks)) c.LastCheckTicks = ticks;
                if (l.Length > 3) c.NotifiedTag = l[3].Trim();
                return c;
            }
            catch { return null; }
        }

        private static void SalvarCache(string latestTag, string url, string notifiedTag,
            string aUrl, string aNome, string aDigest)
        {
            try
            {
                string p = caminhoCache;
                if (p == null) return;
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllLines(p, new[]
                {
                    latestTag ?? "",
                    url ?? LINK,
                    DateTime.UtcNow.Ticks.ToString(),
                    notifiedTag ?? "",
                    aUrl ?? "",
                    aNome ?? "",
                    aDigest ?? ""
                });
            }
            catch { }
        }

        private static void Consultar()
        {
            try
            {
                using (var http = new HttpClient())
                {
                    http.Timeout = TimeSpan.FromSeconds(15);
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("PackDoTio/" + VERSAO_MOD);
                    string json = http.GetStringAsync(API).GetAwaiter().GetResult();
                    using (var doc = JsonDocument.Parse(json))
                    {
                        var root = doc.RootElement;
                        string tag = root.TryGetProperty("tag_name", out var t) ? t.GetString() : null;
                        string url = root.TryGetProperty("html_url", out var u) ? u.GetString() : LINK;

                        string aUrl = "", aNome = "", aDigest = "";
                        try
                        {
                            if (root.TryGetProperty("assets", out var assets))
                            {
                                foreach (var a in assets.EnumerateArray())
                                {
                                    string n = a.TryGetProperty("name", out var nn) ? nn.GetString() : null;
                                    if (string.IsNullOrEmpty(n) || !n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                                    aNome = n;
                                    aUrl = a.TryGetProperty("browser_download_url", out var bu) ? bu.GetString() : "";
                                    aDigest = a.TryGetProperty("digest", out var dg) ? dg.GetString() : "";
                                    break;
                                }
                            }
                        }
                        catch { }

                        var cache = LerCache();
                        string notified = cache == null ? "" : cache.NotifiedTag;
                        SalvarCache(tag, url, notified, aUrl, aNome, aDigest);
                        Dbg("ultima release: " + tag + " asset=" + aNome);
                        if (NovaVersao(tag) && !MesmaTag(notified, tag))
                            PrepararAviso(tag, url, aUrl, aNome, aDigest);
                    }
                }
            }
            catch (Exception e) { Dbg("sem conexao/API falhou: " + e.GetType().Name); }
        }

        private static void PrepararAviso(string tag, string url, string aUrl, string aNome, string aDigest)
        {
            tagPendente = tag;
            urlPendente = string.IsNullOrEmpty(url) ? LINK : url;
            assetUrlPendente = aUrl;
            assetNomePendente = aNome;
            assetDigestPendente = aDigest;
            Dbg("aviso preparado: " + tag + " asset=" + aNome);
        }

        // chamado todo frame pelo ChatModule.LateUpdate
        internal static void Tick(JadeClientUI inst)
        {
            try
            {
                // fora da tela de login (no mundo), nao mostra mais
                if (WhisperContactsModule.EmMundo())
                {
                    if (avisoGo != null && avisoGo.activeSelf) avisoGo.SetActive(false);
                    return;
                }

                if (tagPendente != null)
                {
                    MostrarAvisoLocal();
                    SalvarCache(tagPendente, urlPendente, tagPendente,
                        assetUrlPendente, assetNomePendente, assetDigestPendente);
                    tagPendente = null;
                    urlPendente = null;
                }

                if (avisoGo == null || !avisoGo.activeSelf) return;
                if (baixando) AtualizarTexto("Baixando atualizacao...");
                else if (baixado) AtualizarTexto("Atualizacao baixada!\nFeche o jogo e execute:\n" + Path.GetFileName(caminhoBaixado));
                else if (erroDownload) AtualizarTexto("Falha ao baixar.\nClique para abrir o site.");
            }
            catch (Exception e) { Dbg("ERRO tick: " + e.Message); }
        }

        private static void AtualizarTexto(string txt)
        {
            if (avisoTexto == null || textoAtual == txt) return;
            textoAtual = txt;
            avisoTexto.text = txt;
        }

        private static void MostrarAvisoLocal()
        {
            try
            {
                if (avisoGo == null) CriarAvisoLocal();
                if (avisoGo == null) return;
                urlAviso = urlPendente;
                assetUrl = assetUrlPendente;
                assetNome = assetNomePendente;
                assetDigest = assetDigestPendente;
                baixado = false;
                baixando = false;
                erroDownload = false;
                caminhoBaixado = null;
                textoAtual = "";
                AtualizarTexto("Pack do Tio " + Limpar(tagPendente) + " disponivel!\nClique para baixar");
                avisoGo.SetActive(true);
                Dbg("aviso local exibido");
            }
            catch (Exception e) { Dbg("ERRO aviso local: " + e.Message); }
        }

        private static void OnPanelClick()
        {
            try
            {
                if (baixado && !string.IsNullOrEmpty(caminhoBaixado))
                {
                    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + caminhoBaixado + "\"");
                    return;
                }
                if (!string.IsNullOrEmpty(assetUrl))
                {
                    IniciarDownload();
                    return;
                }
                if (!string.IsNullOrEmpty(urlAviso)) Application.OpenURL(urlAviso);
            }
            catch (Exception e) { Dbg("ERRO clique: " + e.Message); }
        }

        private static void IniciarDownload()
        {
            if (baixando) return;
            baixando = true;
            baixado = false;
            erroDownload = false;
            erroMsg = null;
            string url = assetUrl;
            string nome = assetNome;
            string digest = assetDigest;
            AtualizarTexto("Baixando atualizacao...");
            Dbg("baixando: " + url);
            var t = new Thread(() =>
            {
                try
                {
                    using (var http = new HttpClient())
                    {
                        http.Timeout = TimeSpan.FromMinutes(5);
                        http.DefaultRequestHeaders.UserAgent.ParseAdd("PackDoTio/" + VERSAO_MOD);
                        byte[] bytes = http.GetByteArrayAsync(url).GetAwaiter().GetResult();

                        if (!string.IsNullOrEmpty(digest))
                        {
                            string d = digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                                ? digest.Substring(7) : digest;
                            string hash;
                            using (var sha = SHA256.Create())
                                hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                            if (!hash.Equals(d.Trim(), StringComparison.OrdinalIgnoreCase))
                                throw new Exception("hash SHA-256 nao confere");
                        }

                        string dir = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                        Directory.CreateDirectory(dir);
                        string nomeSeguro = Path.GetFileName(string.IsNullOrEmpty(nome)
                            ? "Pack_do_Tio_update.exe" : nome);
                        string path = Path.Combine(dir, nomeSeguro);
                        File.WriteAllBytes(path, bytes);
                        caminhoBaixado = path;
                        baixado = true;
                        Dbg("download concluido: " + path);
                    }
                }
                catch (Exception e)
                {
                    erroDownload = true;
                    erroMsg = e.Message;
                    Dbg("ERRO download: " + e.Message);
                }
                finally { baixando = false; }
            }) { IsBackground = true };
            t.Start();
        }

        private static void CriarAvisoLocal()
        {
            try
            {
                GameObject canvasGo = new GameObject("PackUpdateCanvas");
                UnityEngine.Object.DontDestroyOnLoad(canvasGo);
                var cv = canvasGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.sortingOrder = 10001;
                canvasGo.AddComponent<GraphicRaycaster>();

                avisoGo = new GameObject("PackUpdatePanel");
                avisoGo.transform.SetParent(canvasGo.transform, false);
                var img = avisoGo.AddComponent<Image>();
                img.color = new Color(0.05f, 0.05f, 0.05f, 0.95f);
                var btn = avisoGo.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener((UnityAction)OnPanelClick);

                var rt = avisoGo.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-80f, -20f);
                rt.sizeDelta = new Vector2(400f, 96f);

                var textGo = new GameObject("Texto");
                textGo.transform.SetParent(avisoGo.transform, false);
                avisoTexto = textGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) avisoTexto.font = TMP_Settings.defaultFontAsset;
                avisoTexto.fontSize = 14f;
                avisoTexto.alignment = TextAlignmentOptions.Center;
                avisoTexto.color = new Color(1f, 0.92f, 0.3f, 1f);
                avisoTexto.raycastTarget = false;
                avisoTexto.canvasRenderer.cull = false;
                var trt = avisoTexto.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(8f, 30f);
                trt.offsetMax = new Vector2(-8f, -4f);

                GameObject xGo = new GameObject("Fechar");
                xGo.transform.SetParent(avisoGo.transform, false);
                var xImg = xGo.AddComponent<Image>();
                xImg.color = new Color(0.3f, 0.1f, 0.1f, 0.9f);
                var xBtn = xGo.AddComponent<Button>();
                xBtn.targetGraphic = xImg;
                xBtn.onClick.AddListener((UnityAction)(() => { try { avisoGo.SetActive(false); } catch { } }));
                var xrt = xGo.GetComponent<RectTransform>();
                xrt.anchorMin = xrt.anchorMax = new Vector2(1f, 1f);
                xrt.pivot = new Vector2(1f, 1f);
                xrt.anchoredPosition = new Vector2(-2f, -2f);
                xrt.sizeDelta = new Vector2(16f, 16f);

                var xTxtGo = new GameObject("X");
                xTxtGo.transform.SetParent(xGo.transform, false);
                var xTxt = xTxtGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) xTxt.font = TMP_Settings.defaultFontAsset;
                xTxt.text = "x";
                xTxt.fontSize = 12f;
                xTxt.alignment = TextAlignmentOptions.Center;
                xTxt.color = Color.white;
                xTxt.raycastTarget = false;
                xTxt.canvasRenderer.cull = false;
                var xtrt = xTxt.rectTransform;
                xtrt.anchorMin = Vector2.zero;
                xtrt.anchorMax = Vector2.one;
                xtrt.offsetMin = Vector2.zero;
                xtrt.offsetMax = Vector2.zero;

                CriarBotaoPainel(avisoGo.transform, "Baixar", "Baixar",
                    new Vector2(-60f, 8f), new Vector2(120f, 22f),
                    new Color(0.18f, 0.45f, 0.24f, 1f),
                    (UnityAction)IniciarDownload);

                CriarBotaoPainel(avisoGo.transform, "GitHub", "GitHub",
                    new Vector2(80f, 8f), new Vector2(90f, 22f),
                    new Color(0.13f, 0.13f, 0.13f, 1f),
                    (UnityAction)(() =>
                    {
                        try { Application.OpenURL(LINK); }
                        catch { }
                    }));

                avisoGo.SetActive(false);
            }
            catch (Exception e) { Dbg("ERRO criar aviso: " + e.Message); }
        }

        private static void CriarBotaoPainel(Transform pai, string nome, string texto,
            Vector2 pos, Vector2 size, Color cor, UnityAction acao)
        {
            try
            {
                GameObject go = new GameObject(nome);
                go.transform.SetParent(pai, false);
                var img = go.AddComponent<Image>();
                img.color = cor;
                var btn = go.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(acao);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;

                var textGo = new GameObject("Texto");
                textGo.transform.SetParent(go.transform, false);
                var text = textGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) text.font = TMP_Settings.defaultFontAsset;
                text.text = texto;
                text.fontSize = 12f;
                text.alignment = TextAlignmentOptions.Center;
                text.color = Color.white;
                text.raycastTarget = false;
                text.canvasRenderer.cull = false;
                var trt = text.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
            }
            catch { }
        }

        private static int[] Parse(string tag)
        {
            var v = new int[3];
            if (string.IsNullOrEmpty(tag)) return v;
            string s = tag.Trim().TrimStart('v', 'V');
            var partes = s.Split('.');
            for (int i = 0; i < 3 && i < partes.Length; i++)
            {
                int n = 0;
                foreach (char c in partes[i])
                {
                    if (c < '0' || c > '9') break;
                    n = n * 10 + (c - '0');
                }
                v[i] = n;
            }
            return v;
        }

        private static bool NovaVersao(string tag)
        {
            var a = Parse(tag);
            var b = Parse(VERSAO_MOD);
            for (int i = 0; i < 3; i++)
            {
                if (a[i] > b[i]) return true;
                if (a[i] < b[i]) return false;
            }
            return false;
        }

        private static bool MesmaTag(string a, string b)
        {
            return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static string Limpar(string tag)
        {
            return (tag ?? "").Trim().TrimStart('v', 'V');
        }
    }
}
