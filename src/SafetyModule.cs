using System;
using System.Diagnostics;
using System.IO;
using BepInEx.Logging;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PackDoTio
{
    // Seguranca: se o jogo atualizar e o mod nao souber da nova versao,
    // mostra um aviso LOCAL na tela de login com botao "DESATIVAR MOD".
    // Tambem cria os .bat de emergencia na pasta do jogo:
    //   DESATIVAR MOD.bat  -> cria o marcador e desliga o mod no proximo boot
    //   ATIVAR MOD.bat     -> apaga o marcador
    //
    // O marcador e BepInEx/config/pack-do-tio.disabled. O plugin checa no Load
    // e, se existir, nao registra nenhum patch.
    public static class SafetyModule
    {
        private const string VERSAO_MIN = "0.53";
        private const string VERSAO_MAX = "0.64";
        private const string MARCADOR = "pack-do-tio.disabled";
        private const string MARCADOR_SESSAO = "pack-do-tio.disabled.session";

        private static ManualLogSource log;
        private static string jogo;
        private static string marcador;
        private static string marcadorSessao;
        private static string versaoJogo = "";
        private static bool mostrarAviso;
        private static bool avisoMostrado;
        private static bool confirmPersistente;
        private static bool painelPequeno;
        private static GameObject avisoGo;
        private static RectTransform avisoRt;
        private static TextMeshProUGUI avisoTexto;
        private static GameObject confirmGo;

        private static void Dbg(string s) { log?.LogInfo("[Seguranca] " + s); }

        public static bool EstaDesativado()
        {
            try
            {
                string j = Directory.GetParent(Application.dataPath).FullName;
                string sessao = Path.Combine(j, "BepInEx", "config", MARCADOR_SESSAO);
                string persistente = Path.Combine(j, "BepInEx", "config", MARCADOR);
                if (File.Exists(sessao))
                {
                    // desativacao temporaria: consome o marcador para o proximo boot
                    // voltar com o mod ativo
                    try { File.Delete(sessao); } catch { }
                    return true;
                }
                return File.Exists(persistente);
            }
            catch { return false; }
        }

        internal static void Init(ManualLogSource logger)
        {
            log = logger;
            try
            {
                jogo = Directory.GetParent(Application.dataPath).FullName;
                marcador = Path.Combine(jogo, "BepInEx", "config", MARCADOR);
                marcadorSessao = Path.Combine(jogo, "BepInEx", "config", MARCADOR_SESSAO);
                CriarBatches();
                LerVersao();
                try
                {
                    File.WriteAllText(Path.Combine(jogo, "BepInEx", "config", "pack-do-tio-version.txt"),
                        UpdateNoticeModule.VERSAO_MOD);
                }
                catch { }
                mostrarAviso = !Suportada(versaoJogo);
                Dbg("versao do jogo='" + versaoJogo + "' suportadas=" + VERSAO_MIN + "-" + VERSAO_MAX +
                    " aviso=" + mostrarAviso);
            }
            catch (Exception e) { Dbg("ERRO init: " + e.Message); }
        }

        private static void LerVersao()
        {
            try
            {
                string vf = Path.Combine(jogo, "version.txt");
                if (File.Exists(vf))
                    versaoJogo = File.ReadAllText(vf).Trim().TrimStart('v', 'V');
            }
            catch { }
        }

        private static bool Suportada(string v)
        {
            if (string.IsNullOrEmpty(v)) return true; // sem version.txt: nao bloqueia
            int[] atual = VersaoNumeros(v);
            int[] min = VersaoNumeros(VERSAO_MIN);
            int[] max = VersaoNumeros(VERSAO_MAX);
            return CompararVersao(atual, min) >= 0 && CompararVersao(atual, max) <= 0;
        }

        private static int[] VersaoNumeros(string v)
        {
            var n = new int[3];
            int idx = 0, val = 0;
            foreach (char c in (v ?? "").Trim().TrimStart('v', 'V'))
            {
                if (c >= '0' && c <= '9') { val = val * 10 + (c - '0'); }
                else if (c == '.' && idx < 2) { n[idx++] = val; val = 0; }
                else break;
            }
            if (idx < 3) n[idx] = val;
            return n;
        }

        private static int CompararVersao(int[] a, int[] b)
        {
            for (int i = 0; i < 3; i++)
            {
                if (a[i] > b[i]) return 1;
                if (a[i] < b[i]) return -1;
            }
            return 0;
        }

        private static void CriarBatches()
        {
            try
            {
                string desativar = Path.Combine(jogo, "DESATIVAR MOD.bat");
                if (!File.Exists(desativar))
                {
                    File.WriteAllText(desativar,
                        "@echo off\r\n" +
                        "echo Desativando o Pack do Tio...\r\n" +
                        "echo disabled > \"%~dp0BepInEx\\config\\" + MARCADOR + "\"\r\n" +
                        "echo Pronto! Abra o jogo novamente.\r\n" +
                        "pause\r\n");
                }

                string ativar = Path.Combine(jogo, "ATIVAR MOD.bat");
                if (!File.Exists(ativar))
                {
                    File.WriteAllText(ativar,
                        "@echo off\r\n" +
                        "del \"%~dp0BepInEx\\config\\" + MARCADOR + "\" 2>nul\r\n" +
                        "del \"%~dp0BepInEx\\config\\" + MARCADOR_SESSAO + "\" 2>nul\r\n" +
                        "echo Pack do Tio ativado. Abra o jogo.\r\n" +
                        "pause\r\n");
                }
            }
            catch (Exception e) { Dbg("ERRO batches: " + e.Message); }
        }

        // chamado todo frame pelo ChatModule.LateUpdate
        internal static void Tick(JadeClientUI inst)
        {
            try
            {
                // no mundo: esconde os paineis de login
                if (WhisperContactsModule.EmMundo())
                {
                    if (avisoGo != null && avisoGo.activeSelf) avisoGo.SetActive(false);
                    if (confirmGo != null && confirmGo.activeSelf) confirmGo.SetActive(false);
                    return;
                }

                // Enter confirma rapidamente; Esc cancela
                if (confirmGo != null && confirmGo.activeSelf)
                {
                    bool enter = false;
                    bool esc = false;
                    try
                    {
                        var kb = UnityEngine.InputSystem.Keyboard.current;
                        if (kb != null)
                        {
                            enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                            esc = kb.escapeKey.wasPressedThisFrame;
                        }
                    }
                    catch { }
                    if (enter)
                    {
                        DesativarEReiniciar(confirmPersistente);
                        return;
                    }
                    if (esc) confirmGo.SetActive(false);
                }

                if (!avisoMostrado)
                {
                    avisoMostrado = true;
                    if (mostrarAviso) CriarAviso();
                    else CriarPainelPequeno();
                }

                // mantem os dois paineis juntos no canto superior direito
                if (painelPequeno && avisoRt != null)
                {
                    float y = UpdateNoticeModule.AvisoAtivo ? -128f : -20f;
                    avisoRt.anchoredPosition = new Vector2(-80f, y);
                }
            }
            catch { }
        }

        private static void CriarPainelPequeno()
        {
            try
            {
                painelPequeno = true;
                GameObject canvasGo = new GameObject("PackSafetyCanvas");
                UnityEngine.Object.DontDestroyOnLoad(canvasGo);
                var cv = canvasGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.sortingOrder = 10002;
                canvasGo.AddComponent<GraphicRaycaster>();

                avisoGo = new GameObject("PackSafetySmall");
                avisoGo.transform.SetParent(canvasGo.transform, false);
                var img = avisoGo.AddComponent<Image>();
                img.color = new Color(0.04f, 0.04f, 0.04f, 0.82f);
                var rt = avisoGo.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-80f, UpdateNoticeModule.AvisoAtivo ? -128f : -20f);
                rt.sizeDelta = new Vector2(340f, 30f);
                avisoRt = rt;

                var textGo = new GameObject("Texto");
                textGo.transform.SetParent(avisoGo.transform, false);
                avisoTexto = textGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) avisoTexto.font = TMP_Settings.defaultFontAsset;
                avisoTexto.fontSize = 12f;
                avisoTexto.alignment = TextAlignmentOptions.Left;
                avisoTexto.color = new Color(1f, 0.92f, 0.3f, 1f);
                avisoTexto.raycastTarget = false;
                avisoTexto.canvasRenderer.cull = false;
                avisoTexto.text = "Pack do Tio " + UpdateNoticeModule.VERSAO_MOD;
                var trt = avisoTexto.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(8f, 0f);
                trt.offsetMax = new Vector2(-168f, 0f);

                GameObject btnGo = new GameObject("Desativar");
                btnGo.transform.SetParent(avisoGo.transform, false);
                var bImg = btnGo.AddComponent<Image>();
                bImg.color = new Color(0.4f, 0.08f, 0.08f, 0.95f);
                var btn = btnGo.AddComponent<Button>();
                btn.targetGraphic = bImg;
                btn.onClick.AddListener((UnityAction)(() => PedirConfirmacao(false)));
                var brt = btnGo.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(1f, 0.5f);
                brt.anchorMax = new Vector2(1f, 0.5f);
                brt.pivot = new Vector2(1f, 0.5f);
                brt.anchoredPosition = new Vector2(-4f, 0f);
                brt.sizeDelta = new Vector2(80f, 24f);

                var bTextGo = new GameObject("Texto");
                bTextGo.transform.SetParent(btnGo.transform, false);
                var bText = bTextGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) bText.font = TMP_Settings.defaultFontAsset;
                bText.text = "Desativar";
                bText.fontSize = 11f;
                bText.alignment = TextAlignmentOptions.Center;
                bText.color = Color.white;
                bText.raycastTarget = false;
                bText.canvasRenderer.cull = false;
                var btrt = bText.rectTransform;
                btrt.anchorMin = Vector2.zero;
                btrt.anchorMax = Vector2.one;
                btrt.offsetMin = Vector2.zero;
                btrt.offsetMax = Vector2.zero;

                GameObject ghGo = new GameObject("GitHub");
                ghGo.transform.SetParent(avisoGo.transform, false);
                var ghImg = ghGo.AddComponent<Image>();
                ghImg.color = new Color(0.13f, 0.13f, 0.13f, 0.95f);
                var ghBtn = ghGo.AddComponent<Button>();
                ghBtn.targetGraphic = ghImg;
                ghBtn.onClick.AddListener((UnityAction)(() =>
                {
                    try { Application.OpenURL("https://github.com/gmatiasfriske/pack-do-tio"); }
                    catch { }
                }));
                var ghrt = ghGo.GetComponent<RectTransform>();
                ghrt.anchorMin = new Vector2(1f, 0.5f);
                ghrt.anchorMax = new Vector2(1f, 0.5f);
                ghrt.pivot = new Vector2(1f, 0.5f);
                ghrt.anchoredPosition = new Vector2(-88f, 0f);
                ghrt.sizeDelta = new Vector2(74f, 24f);

                var ghTextGo = new GameObject("Texto");
                ghTextGo.transform.SetParent(ghGo.transform, false);
                var ghText = ghTextGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) ghText.font = TMP_Settings.defaultFontAsset;
                ghText.text = "GitHub";
                ghText.fontSize = 11f;
                ghText.alignment = TextAlignmentOptions.Center;
                ghText.color = Color.white;
                ghText.raycastTarget = false;
                ghText.canvasRenderer.cull = false;
                var ghtrt = ghText.rectTransform;
                ghtrt.anchorMin = Vector2.zero;
                ghtrt.anchorMax = Vector2.one;
                ghtrt.offsetMin = Vector2.zero;
                ghtrt.offsetMax = Vector2.zero;

                Dbg("painel pequeno de desativar criado");
            }
            catch (Exception e) { Dbg("ERRO painel pequeno: " + e.Message); }
        }

        private static void CriarAviso()
        {
            try
            {
                painelPequeno = false;
                GameObject canvasGo = new GameObject("PackSafetyCanvas");
                UnityEngine.Object.DontDestroyOnLoad(canvasGo);
                var cv = canvasGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.sortingOrder = 10002;
                canvasGo.AddComponent<GraphicRaycaster>();

                avisoGo = new GameObject("PackSafetyPanel");
                avisoGo.transform.SetParent(canvasGo.transform, false);
                var img = avisoGo.AddComponent<Image>();
                img.color = new Color(0.04f, 0.04f, 0.04f, 0.96f);
                var rt = avisoGo.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(580f, 180f);

                var textGo = new GameObject("Texto");
                textGo.transform.SetParent(avisoGo.transform, false);
                avisoTexto = textGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) avisoTexto.font = TMP_Settings.defaultFontAsset;
                avisoTexto.fontSize = 16f;
                avisoTexto.alignment = TextAlignmentOptions.Center;
                avisoTexto.color = new Color(1f, 0.92f, 0.3f, 1f);
                avisoTexto.raycastTarget = false;
                avisoTexto.canvasRenderer.cull = false;
                avisoTexto.text = "Pack do Tio\nO jogo esta na versao v" + versaoJogo +
                    " e esta versao do mod suporta v" + VERSAO_MIN + " ate v" + VERSAO_MAX + ".\n" +
                    "Clique em DESATIVAR MOD para jogar sem o mod.";
                var trt = avisoTexto.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(10f, 45f);
                trt.offsetMax = new Vector2(-10f, -10f);

                GameObject btnGo = new GameObject("Desativar");
                btnGo.transform.SetParent(avisoGo.transform, false);
                var bImg = btnGo.AddComponent<Image>();
                bImg.color = new Color(0.45f, 0.08f, 0.08f, 1f);
                var btn = btnGo.AddComponent<Button>();
                btn.targetGraphic = bImg;
                btn.onClick.AddListener((UnityAction)(() => PedirConfirmacao(false)));
                var brt = btnGo.GetComponent<RectTransform>();
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0f);
                brt.pivot = new Vector2(0.5f, 0f);
                brt.anchoredPosition = new Vector2(-70f, 14f);
                brt.sizeDelta = new Vector2(220f, 34f);

                var bTextGo = new GameObject("Texto");
                bTextGo.transform.SetParent(btnGo.transform, false);
                var bText = bTextGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) bText.font = TMP_Settings.defaultFontAsset;
                bText.text = "DESATIVAR MOD";
                bText.fontSize = 15f;
                bText.alignment = TextAlignmentOptions.Center;
                bText.color = Color.white;
                bText.raycastTarget = false;
                bText.canvasRenderer.cull = false;
                var btrt = bText.rectTransform;
                btrt.anchorMin = Vector2.zero;
                btrt.anchorMax = Vector2.one;
                btrt.offsetMin = Vector2.zero;
                btrt.offsetMax = Vector2.zero;

                GameObject ghGo = new GameObject("GitHub");
                ghGo.transform.SetParent(avisoGo.transform, false);
                var ghImg = ghGo.AddComponent<Image>();
                ghImg.color = new Color(0.13f, 0.13f, 0.13f, 1f);
                var ghBtn = ghGo.AddComponent<Button>();
                ghBtn.targetGraphic = ghImg;
                ghBtn.onClick.AddListener((UnityAction)(() =>
                {
                    try { Application.OpenURL("https://github.com/gmatiasfriske/pack-do-tio"); }
                    catch { }
                }));
                var ghrt = ghGo.GetComponent<RectTransform>();
                ghrt.anchorMin = ghrt.anchorMax = new Vector2(0.5f, 0f);
                ghrt.pivot = new Vector2(0.5f, 0f);
                ghrt.anchoredPosition = new Vector2(100f, 14f);
                ghrt.sizeDelta = new Vector2(110f, 34f);

                var ghTextGo = new GameObject("Texto");
                ghTextGo.transform.SetParent(ghGo.transform, false);
                var ghText = ghTextGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) ghText.font = TMP_Settings.defaultFontAsset;
                ghText.text = "GitHub";
                ghText.fontSize = 14f;
                ghText.alignment = TextAlignmentOptions.Center;
                ghText.color = Color.white;
                ghText.raycastTarget = false;
                ghText.canvasRenderer.cull = false;
                var ghtrt = ghText.rectTransform;
                ghtrt.anchorMin = Vector2.zero;
                ghtrt.anchorMax = Vector2.one;
                ghtrt.offsetMin = Vector2.zero;
                ghtrt.offsetMax = Vector2.zero;

                Dbg("aviso de versao exibido");
            }
            catch (Exception e) { Dbg("ERRO criar aviso: " + e.Message); }
        }

        private static void PedirConfirmacao(bool persistente)
        {
            try
            {
                confirmPersistente = persistente;
                if (confirmGo == null) CriarConfirmacao();
                if (confirmGo != null) confirmGo.SetActive(true);
            }
            catch (Exception e) { Dbg("ERRO confirmacao: " + e.Message); }
        }

        private static void CriarConfirmacao()
        {
            try
            {
                GameObject canvasGo = new GameObject("PackConfirmCanvas");
                UnityEngine.Object.DontDestroyOnLoad(canvasGo);
                var cv = canvasGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.sortingOrder = 10003;
                canvasGo.AddComponent<GraphicRaycaster>();

                confirmGo = new GameObject("PackConfirmPanel");
                confirmGo.transform.SetParent(canvasGo.transform, false);
                var img = confirmGo.AddComponent<Image>();
                img.color = new Color(0.04f, 0.04f, 0.04f, 0.97f);
                var rt = confirmGo.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(500f, 150f);

                var textGo = new GameObject("Texto");
                textGo.transform.SetParent(confirmGo.transform, false);
                var txt = textGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) txt.font = TMP_Settings.defaultFontAsset;
                txt.fontSize = 15f;
                txt.alignment = TextAlignmentOptions.Center;
                txt.color = Color.white;
                txt.raycastTarget = false;
                txt.canvasRenderer.cull = false;
                txt.text = "Tem certeza que deseja desativar o Pack do Tio?\n" +
                    "O jogo vai fechar e abrir novamente.";
                var trt = txt.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(10f, 55f);
                trt.offsetMax = new Vector2(-10f, -10f);

                CriarBotaoConfirmacao(confirmGo.transform, "Sim", "Sim, desativar",
                    new Vector2(-110f, 14f), new Vector2(190f, 32f),
                    new Color(0.45f, 0.08f, 0.08f, 1f),
                    (UnityAction)(() => DesativarEReiniciar(confirmPersistente)));

                CriarBotaoConfirmacao(confirmGo.transform, "Cancelar", "Cancelar",
                    new Vector2(110f, 14f), new Vector2(150f, 32f),
                    new Color(0.18f, 0.18f, 0.18f, 1f),
                    (UnityAction)(() => { if (confirmGo != null) confirmGo.SetActive(false); }));

                confirmGo.SetActive(false);
            }
            catch (Exception e) { Dbg("ERRO criar confirmacao: " + e.Message); }
        }

        private static void CriarBotaoConfirmacao(Transform pai, string nome, string texto,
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

                var tGo = new GameObject("Texto");
                tGo.transform.SetParent(go.transform, false);
                var t = tGo.AddComponent<TextMeshProUGUI>();
                if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
                t.text = texto;
                t.fontSize = 14f;
                t.alignment = TextAlignmentOptions.Center;
                t.color = Color.white;
                t.raycastTarget = false;
                t.canvasRenderer.cull = false;
                var trt = t.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
            }
            catch { }
        }

        private static void DesativarEReiniciar(bool persistente)
        {
            try
            {
                string marker = persistente ? marcador : marcadorSessao;
                if (string.IsNullOrEmpty(marker))
                    marker = Path.Combine(jogo, "BepInEx", "config",
                        persistente ? MARCADOR : MARCADOR_SESSAO);
                File.WriteAllText(marker, "disabled");
                Dbg(persistente ? "marcador PERSISTENTE criado" : "marcador de SESSAO criado");

                string exe = Path.Combine(jogo, "Project Jade MMO.exe");
                try
                {
                    var atual = Process.GetCurrentProcess().MainModule.FileName;
                    if (!string.IsNullOrEmpty(atual) && File.Exists(atual)) exe = atual;
                }
                catch { }
                string nomeExe = Path.GetFileName(exe);
                string bat = Path.Combine(jogo, "reiniciar-pack-do-tio.bat");
                File.WriteAllText(bat,
                    "@echo off\r\n" +
                    "timeout /t 3 /nobreak >nul\r\n" +
                    "taskkill /f /im \"" + nomeExe + "\" >nul 2>&1\r\n" +
                    "timeout /t 2 /nobreak >nul\r\n" +
                    "start \"\" \"%~dp0" + nomeExe + "\"\r\n" +
                    "del \"%~f0\"\r\n");

                var psi = new ProcessStartInfo("cmd.exe", "/c \"" + bat + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                Process.Start(psi);
                Application.Quit();
            }
            catch (Exception e)
            {
                Dbg("ERRO reiniciar: " + e.Message);
                try { if (avisoTexto != null) avisoTexto.text = "Mod desativado.\nFeche o jogo e abra novamente."; } catch { }
            }
        }
    }
}
