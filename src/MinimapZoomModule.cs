using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using BepInEx.Logging;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PackDoTio
{
    public static class MinimapZoomModule
    {
        private static ManualLogSource log;
        private const float MIN = 15f, MAX = 500f, STEP = 5f, DEFAULT = 45f;
        private static string ConfigDir()
        {
            try
            {
                string dataPath = Application.dataPath;
                string jogo = Directory.GetParent(dataPath).FullName;
                return Path.Combine(jogo, "BepInEx", "config", "pack-do-tio");
            }
            catch
            {
                return Path.Combine(Path.GetTempPath(), "pack-do-tio");
            }
        }

        private static string ZoomFile => Path.Combine(ConfigDir(), "zoom.txt");
        private static string ConfigFile => Path.Combine(ConfigDir(), "config.json");

        internal static void Dbg(string msg)
        {
            try { log?.LogInfo("[PackDoTio] " + msg); } catch { }
            try { UnityEngine.Debug.Log("[PackDoTio] " + msg); } catch { }
            try
            {
                string dir = ConfigDir();
                Directory.CreateDirectory(dir);
                using (var fs = new FileStream(Path.Combine(dir, "debug.txt"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                using (var sw = new StreamWriter(fs))
                {
                    sw.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg);
                    sw.Flush();
                }
            }
            catch { }
        }

        private static string Fmt(float v)
        {
            string s = Mathf.RoundToInt(v).ToString(System.Globalization.CultureInfo.InvariantCulture);
            string r = "";
            int c = 0;
            for (int i = s.Length - 1; i >= 0; i--)
            {
                r = s[i] + r;
                if (++c % 3 == 0 && i > 0) r = " " + r;
            }
            return r;
        }

        internal static void Init(ManualLogSource logger)
        {
            log = logger;
            Dbg("MODULO CARREGADO");
            if (!consoleInitFeito) { consoleInitFeito = true; AjustarConsole(false); }
        }

        // Na 1a execucao o console fica ligado (mostra o progresso do interop).
        // Quando o mundo carrega, esconde o console DESTA sessao e desliga para os
        // proximos boots. Nos boots seguintes, esconde imediatamente.
        private static bool consoleInitFeito = false;
        private static bool consoleAwakeFeito = false;

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        private const int SW_HIDE = 0;

        private static void EsconderConsole()
        {
            try
            {
                IntPtr h = GetConsoleWindow();
                if (h != IntPtr.Zero) ShowWindow(h, SW_HIDE);
                Dbg("Console escondido");
            }
            catch (Exception e) { Dbg("ERRO esconder console: " + e.Message); }
        }

        internal static void AjustarConsole(bool esconderAgora)
        {
            try
            {
                // Application.dataPath = <jogo>/Project Jade MMO_Data
                string dataPath = Application.dataPath;
                string jogo = Directory.GetParent(dataPath).FullName;
                string cfg = Path.Combine(jogo, "BepInEx", "config", "BepInEx.cfg");
                string marker = Path.Combine(jogo, "BepInEx", "config", "packdo-tio-init.txt");
                bool primeira = !File.Exists(marker);

                if (primeira)
                {
                    // primeira vez: cria marcador
                    File.WriteAllText(marker, "ok");
                    Dbg("Primeira execucao: console sera escondido apos o mapa carregar");
                }

                // SEMPRE garante o cfg com o console desligado (o instalador pode
                // copiar Enabled=true por cima numa atualizacao).
                if (File.Exists(cfg))
                {
                    var linhas = File.ReadAllLines(cfg);
                    bool sec = false;
                    bool mudou = false;
                    for (int i = 0; i < linhas.Length; i++)
                    {
                        if (linhas[i].StartsWith("[")) sec = linhas[i].Trim() == "[Logging.Console]";
                        else if (sec && linhas[i].Trim().StartsWith("Enabled"))
                        {
                            if (linhas[i].Trim() != "Enabled = false") { linhas[i] = "Enabled = false"; mudou = true; }
                        }
                    }
                    if (mudou) File.WriteAllLines(cfg, linhas);
                }

                // primeira vez: so esconde quando o mundo carregar.
                // proximos boots: esconde imediatamente.
                if (!primeira || esconderAgora) EsconderConsole();
            }
            catch (Exception e) { Dbg("ERRO ajustar console: " + e.Message); }
        }

        // ==================== ESTADO GLOBAL ====================
        private static int offVisible = -1, offView = -1, offMapCamera = -1, offAvailable = -1;
        private static bool init = false;
        private static int frames = 0;
        private static int mapaTentado = 0;
        private static bool mapaAbertoInicial = false;
        private static JadeMapPanel mapPanel = null;
        private static TextMeshProUGUI coordLabel = null;
        private static TextMeshProUGUI zoomLabel = null;
        private static UnityEngine.UI.Image zoomBg = null;
        private static TextMeshProUGUI[] dirLabels = new TextMeshProUGUI[4];
        private static UnityEngine.UI.Image[] dirBg = new UnityEngine.UI.Image[4];
        private static GameObject labelCanvas = null;
        private static readonly string[] dirTexto = { "N", "S", "O", "L" };
        private static float currentZoom = DEFAULT;
        private static float originX = 12304f;
        private static float originZ = 8259f;
        private static float rotationDeg = 45f;
        private static bool invertX = false;
        private static bool invertY = false;

        // ==================== PATCH JADEMAPPANEL.AWAKE (INICIALIZA QUANDO MAPA E CRIADO) ====================
        [HarmonyPatch(typeof(JadeMapPanel), "Awake")]
        public static class PlayerStartPatch
        {
            static void Postfix(JadeMapPanel __instance)
            {
                try
                {
                    Dbg("JadeMapPanel.Awake executado");
                    mapPanel = __instance;
                    if (!consoleAwakeFeito) { consoleAwakeFeito = true; AjustarConsole(true); }
                    if (!init)
                    {
                        offVisible = Native.Offset(typeof(JadeMapPanel), "visibleHalfSize");
                        offView = Native.Offset(typeof(JadeMapPanel), "view");
                        offMapCamera = Native.Offset(typeof(JadeMapPanel), "mapCamera");
                        offAvailable = Native.Offset(typeof(JadeMapPanel), "available");
                        Dbg("offsets: visible=" + offVisible + " view=" + offView +
                            " mapCamera=" + offMapCamera + " available=" + offAvailable);

                        try
                        {
                            if (File.Exists(ZoomFile))
                                currentZoom = float.Parse(File.ReadAllText(ZoomFile),
                                    System.Globalization.CultureInfo.InvariantCulture);
                            if (currentZoom > MAX) currentZoom = MAX;
                            if (currentZoom < MIN) currentZoom = MIN;
                        }
                        catch { }
                        Dbg("zoom salvo=" + currentZoom);

                        try
                        {
                            string cfg = File.ReadAllText(ConfigFile);
                            using (var doc = System.Text.Json.JsonDocument.Parse(cfg))
                            {
                                var root = doc.RootElement;
                                System.Text.Json.JsonElement c;
                                if (root.TryGetProperty("coords", out c))
                                {
                                    System.Text.Json.JsonElement v;
                                    if (c.TryGetProperty("origin_x", out v)) originX = v.GetSingle();
                                    if (c.TryGetProperty("origin_z", out v)) originZ = v.GetSingle();
                                    if (c.TryGetProperty("rotation_degrees", out v)) rotationDeg = v.GetSingle();
                                    if (c.TryGetProperty("invert_x", out v)) invertX = v.GetBoolean();
                                    if (c.TryGetProperty("invert_y", out v)) invertY = v.GetBoolean();
                                }
                            }
                        }
                        catch { }
                        Dbg("origem=" + originX + "," + originZ + " rot=" + rotationDeg +
                            " invX=" + invertX + " invY=" + invertY);

                        init = true;
                        Dbg("INIT CONCLUIDO");
                    }

                    // Criar label
                    CriarLabelSeNecessario();
                }
                catch (Exception e) { Dbg("ERRO JadeMapPanel.Awake: " + e.Message); }
            }

            internal static void AbrirMapa(JadeMapPanel painel)
            {
                try
                {
                    var prop = typeof(JadeMapPanel).GetProperty("IsOpen",
                        BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                    if (prop != null)
                    {
                        var setter = prop.GetSetMethod(true);
                        if (setter != null)
                        {
                            setter.Invoke(painel, new object[] { true });
                            Dbg("IsOpen definido via setter privado");
                            return;
                        }
                        if (prop.CanWrite)
                        {
                            prop.SetValue(painel, true);
                            Dbg("IsOpen definido via reflexao");
                            return;
                        }
                    }
                    string[] nomes = { "Open", "Show", "Toggle", "OpenMap", "ToggleMap", "SetOpen", "SetVisible" };
                    foreach (var nome in nomes)
                    {
                        var metodo = typeof(JadeMapPanel).GetMethod(nome,
                            BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic);
                        if (metodo != null && metodo.GetParameters().Length == 0)
                        {
                            metodo.Invoke(painel, null);
                            Dbg("Mapa aberto via metodo " + nome + " | IsOpen agora=" + painel.IsOpen);
                            return;
                        }
                    }
                    Dbg("AbrirMapa: nenhum metodo/setter encontrado");
                }
                catch (Exception e) { Dbg("ERRO AbrirMapa: " + e.Message); }
            }

            private static void CriarLabelSeNecessario()
            {
                if (coordLabel != null) return;
                try
                {
                    GameObject canvasGo = new GameObject("PackDoTioCanvas");
                    UnityEngine.Object.DontDestroyOnLoad(canvasGo);
                    Canvas cv = canvasGo.AddComponent<Canvas>();
                    cv.renderMode = RenderMode.ScreenSpaceOverlay;
                    cv.sortingOrder = 9999;
                    canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();
                    GameObject textGo = new GameObject("PackDoTioCoords");
                    textGo.transform.SetParent(canvasGo.transform, false);
                    coordLabel = textGo.AddComponent<TextMeshProUGUI>();
                    if (TMP_Settings.defaultFontAsset != null)
                        coordLabel.font = TMP_Settings.defaultFontAsset;
                    RectTransform rt = coordLabel.rectTransform;
                    rt.anchoredPosition = Vector2.zero;
                    rt.sizeDelta = new Vector2(500, 50);
                    coordLabel.enableAutoSizing = false;
                    coordLabel.fontSize = 14;
                    coordLabel.richText = true;
                    coordLabel.color = new Color(1f, 0.9f, 0.2f, 1f);
                    coordLabel.alignment = TextAlignmentOptions.Center;
                    coordLabel.raycastTarget = false;
                    coordLabel.text = "X ---   Y ---";
                    coordLabel.canvasRenderer.cull = false;
                    labelCanvas = canvasGo;
                    coordLabel.gameObject.SetActive(false);
                    Dbg("LABEL PROPRIO CRIADO");

                    for (int i = 0; i < 4; i++)
                    {
                        GameObject bgGo = new GameObject("PackDirBg" + i);
                        bgGo.transform.SetParent(canvasGo.transform, false);
                        UnityEngine.UI.Image bg = bgGo.AddComponent<UnityEngine.UI.Image>();
                        bg.color = new Color(0f, 0f, 0f, 0.1f);
                        bg.raycastTarget = false;
                        bg.rectTransform.sizeDelta = new Vector2(30f, 24f);
                        dirBg[i] = bg;

                        GameObject dgo = new GameObject("PackDir" + i);
                        dgo.transform.SetParent(bgGo.transform, false);
                        TextMeshProUGUI d = dgo.AddComponent<TextMeshProUGUI>();
                        if (TMP_Settings.defaultFontAsset != null) d.font = TMP_Settings.defaultFontAsset;
                        d.fontSize = 18;
                        d.color = Color.white;
                        d.alignment = TextAlignmentOptions.Center;
                        d.raycastTarget = false;
                        d.text = dirTexto[i];
                        d.rectTransform.sizeDelta = new Vector2(30f, 24f);
                        d.canvasRenderer.cull = false;
                        dirLabels[i] = d;
                        bgGo.SetActive(false);
                    }

                    // Texto do percentual de zoom (canto inferior direito do mapa)
                    GameObject zBgGo = new GameObject("PackZoomBg");
                    zBgGo.transform.SetParent(canvasGo.transform, false);
                    zoomBg = zBgGo.AddComponent<UnityEngine.UI.Image>();
                    zoomBg.color = new Color(0f, 0f, 0f, 0.5f);
                    zoomBg.raycastTarget = false;
                    zoomBg.rectTransform.sizeDelta = new Vector2(48f, 20f);
                    zBgGo.SetActive(false);

                    GameObject zGo = new GameObject("PackZoomText");
                    zGo.transform.SetParent(zBgGo.transform, false);
                    zoomLabel = zGo.AddComponent<TextMeshProUGUI>();
                    if (TMP_Settings.defaultFontAsset != null) zoomLabel.font = TMP_Settings.defaultFontAsset;
                    zoomLabel.fontSize = 14;
                    zoomLabel.color = Color.white;
                    zoomLabel.alignment = TextAlignmentOptions.Center;
                    zoomLabel.raycastTarget = false;
                    zoomLabel.rectTransform.sizeDelta = new Vector2(48f, 20f);
                    zoomLabel.text = "100%";
                    zoomLabel.canvasRenderer.cull = false;

                    Dbg("Setas criadas: 4 marcadores nos cantos");
                }
                catch (Exception e) { Dbg("ERRO CriarLabel: " + e.Message); }
            }
        }

        // ==================== PATCH JADEMAPPANEL.BEFORERENDER (ZOOM + COORDS + SETAS) ====================
        // O jogo NAO chama Update/Tick; o loop real e BeforeRender/AfterRender.
        [HarmonyPatch(typeof(JadeMapPanel), "BeforeRender")]
        public static class MapUpdatePatch
        {
            static void Postfix(JadeMapPanel __instance)
            {
                try
                {
                    frames++;

                    if (!init) return;

                    // Abrir o mapa UMA vez ao entrar no jogo.
                    // Depois que ele abriu (ou se o jogo ja abriu), nao reabrir
                    // quando o jogador fechar de proposito.
                    if (!mapaAbertoInicial && __instance.IsOpen)
                    {
                        mapaAbertoInicial = true;
                        Dbg("Mapa inicial ja estava aberto");
                    }
                    if (!mapaAbertoInicial && !__instance.IsOpen && mapaTentado < 60 && frames % 30 == 0 && offAvailable >= 0)
                    {
                        int disponivel = Native.ReadInt(__instance.Pointer, offAvailable);
                        if (disponivel != 0)
                        {
                            mapaTentado++;
                            PlayerStartPatch.AbrirMapa(__instance);
                            if (__instance.IsOpen)
                            {
                                mapaAbertoInicial = true;
                                Dbg("Mapa aberto no inicio; nao sera reaberto");
                            }
                        }
                    }

                    // Aplicar zoom (escrever direto na CAMERA do mapa = o que renderiza)
                    if (currentZoom >= 0)
                    {
                        if (offVisible >= 0)
                            Native.WriteFloat(__instance.Pointer + offVisible, 0, currentZoom);
                        try
                        {
                            if (offView >= 0 && offMapCamera >= 0)
                            {
                                IntPtr camPtr = Native.ReadRef(__instance.Pointer, offMapCamera);
                                if (camPtr != IntPtr.Zero)
                                {
                                    var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                                        .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(camPtr);
                                    var cam = ob == null ? null : ob.Cast<UnityEngine.Camera>();
                                    if (cam != null) cam.orthographicSize = currentZoom;
                                }
                            }
                        }
                        catch { }
                    }

                    // Coordenadas: sempre visiveis quando o jogador esta no mundo.
                    // Com o mapa aberto ficam abaixo dele; com o mapa fechado sobem
                    // para o topo da tela. Setas e zoom so aparecem com o mapa aberto.
                    if (coordLabel != null)
                    {
                        string pos = ObterPosicao(__instance);
                        bool temPos = pos != null;
                        bool mapaAberto = __instance.IsOpen;

                        if (coordLabel.gameObject.activeSelf != temPos)
                        {
                            coordLabel.gameObject.SetActive(temPos);
                        }
                        foreach (var d in dirLabels) if (d != null && d.gameObject.activeSelf != mapaAberto) d.gameObject.SetActive(mapaAberto);
                        foreach (var b in dirBg) if (b != null && b.gameObject.activeSelf != mapaAberto) b.gameObject.SetActive(mapaAberto);
                        if (zoomBg != null && zoomBg.gameObject.activeSelf != mapaAberto) zoomBg.gameObject.SetActive(mapaAberto);

                        if (temPos)
                        {
                            if (coordLabel.text != pos)
                                coordLabel.text = pos;
                            AtualizacoPosicao(__instance, mapaAberto);
                        }
                    }

                    // Zoom com scroll
                    Mouse mouse = Mouse.current;
                    if (mouse == null) return;
                    Vector2 mp = mouse.position.ReadValue();

                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) < 0.01f) return;

                    float sh = Screen.height;
                    bool sobre = false;
                    if (offView >= 0)
                    {
                        IntPtr viewPtr = Native.ReadRef(__instance.Pointer, offView);
                        if (viewPtr != IntPtr.Zero)
                        {
                            var baseObj = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                                .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(viewPtr);
                            RawImage view = baseObj == null ? null : baseObj.Cast<RawImage>();
                            if (view != null && view.rectTransform != null)
                            {
                                // Mouse.position = pixels da TELA; transform.position = coordenadas do CANVAS.
                                // Converter o centro do mapa para coordenadas de tela.
                                Vector2 tela = RectTransformUtility.WorldToScreenPoint(null, view.transform.position);
                                // tamanho real em pixels da tela (rect local * escala do canvas)
                                Vector3 s = view.rectTransform.lossyScale;
                                Rect r = view.rectTransform.rect;
                                float hw = r.width * Mathf.Abs(s.x) / 2f;
                                float hh = r.height * Mathf.Abs(s.y) / 2f;
                                if (hw < 1f) hw = 150f;
                                if (hh < 1f) hh = 150f;
                                sobre = mp.x >= tela.x - hw && mp.x <= tela.x + hw &&
                                        mp.y >= tela.y - hh && mp.y <= tela.y + hh;
                            }
                        }
                    }
                    // SEM fallback: so da zoom se o cursor estiver REALMENTE sobre o minimapa
                    if (!sobre) return;

                    IntPtr p = __instance.Pointer + offVisible;
                    float atual = currentZoom >= 0 ? currentZoom : Native.ReadFloat(p, 0);
                    float novo = Mathf.Clamp(atual + (scroll > 0 ? -STEP : STEP), MIN, MAX);
                    currentZoom = novo;
                    try { File.WriteAllText(ZoomFile, novo.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
                    catch { }
                    Native.WriteFloat(p, 0, novo);
                    if (frames % 100 == 0) Dbg("zoom: " + atual.ToString("F2") + " -> " + novo.ToString("F2"));
                }
                catch (Exception e)
                {
                    if (frames % 100 == 0) Dbg("ERRO MapUpdate: " + e.Message);
                }
            }

            internal static string ObterPosicao(JadeMapPanel painel)
            {
                try
                {
                    // So mostra coordenadas quando o personagem local existe no mundo.
                    // No login/selecao de personagem nao existe SimpleMove local.
                    SimpleMove local = null;
                    var players = UnityEngine.Resources.FindObjectsOfTypeAll<SimpleMove>();
                    if (players != null)
                    {
                        for (int i = 0; i < players.Length; i++)
                        {
                            if (players[i] != null && players[i].isLocalPlayer)
                            {
                                local = players[i];
                                break;
                            }
                        }
                    }
                    if (local == null) return null;

                    // A camera principal segue o jogador local; usar a posicao dela
                    // mantem a calibragem de origem/rotacao que ja existia.
                    var cam = UnityEngine.Camera.main;
                    Vector3 p;
                    if (cam != null)
                    {
                        p = cam.transform.position;
                    }
                    else
                    {
                        var tr = local.transform;
                        if (tr == null) return null;
                        p = tr.position;
                    }
                    // Des-rotacionar o mapa (girado 45°): aplicar rotacao inversa
                    // para que andar num eixo mude apenas um eixo exibido.
                    // No modo original (botao), rotacao = 0 (diagonal, do professor).
                    float rot = rotationDeg;
                    double rad = rot * Math.PI / 180.0;
                    double cos = Math.Cos(rad), sin = Math.Sin(rad);
                    float dx = p.x - originX;
                    float dz = p.z - originZ;
                    float rx = (float)(dx * cos + dz * sin);
                    float rz = (float)(-dx * sin + dz * cos);
                    if (invertX) rx = -rx;
                    if (invertY) rz = -rz;
                    return "<color=#FFD633>X:</color> <color=#FFFFFF>" + Fmt(rx) +
                           "</color>   <color=#FFD633>Y:</color> <color=#FFFFFF>" + Fmt(rz) + "</color>";
                }
                catch { return null; }
            }

            private static RectTransform markerParent = null;

            private static void AtualizacoPosicao(JadeMapPanel painel, bool mapaAberto)
            {
                try
                {
                    if (!mapaAberto)
                    {
                        if (coordLabel.rectTransform != null)
                        {
                            coordLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
                            coordLabel.rectTransform.anchorMax = new Vector2(0f, 1f);
                            coordLabel.rectTransform.pivot = new Vector2(0f, 1f);
                            coordLabel.alignment = TextAlignmentOptions.TopLeft;
                            coordLabel.rectTransform.anchoredPosition = new Vector2(3f, -3f);
                            coordLabel.gameObject.SetActive(true);
                            coordLabel.canvasRenderer.cull = false;
                        }
                        return;
                    }

                    if (coordLabel.rectTransform == null) return;
                    coordLabel.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                    coordLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    coordLabel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    coordLabel.alignment = TextAlignmentOptions.Center;

                    Vector3 vp = ViewPos(painel);
                    if (vp == Vector3.zero) return;

                    // Posicionar o texto da coordenada abaixo do mapa
                    Vector2 centro = new Vector2(vp.x - Screen.width / 2f,
                                                vp.y - Screen.height / 2f);
                    coordLabel.rectTransform.anchoredPosition =
                        new Vector2(centro.x, centro.y - 105f);

                    // Parentar os marcadores DIRETO ao RawImage do mapa.
                    // Assim eles seguem o mapa automaticamente e ficam nos cantos.
                    RawImage view = GetView(painel);
                    if (view != null && view.rectTransform != markerParent)
                    {
                        markerParent = view.rectTransform;
                        for (int i = 0; i < 4; i++)
                            if (dirBg[i] != null)
                                dirBg[i].rectTransform.SetParent(markerParent, false);
                        if (zoomBg != null)
                            zoomBg.rectTransform.SetParent(markerParent, false);
                    }

                    if (markerParent != null)
                    {
                        Rect r = markerParent.rect;
                        float mx = r.width / 2f - 16f;
                        float my = r.height / 2f - 14f;
                        Vector2[] cantos;
                        Vector2[] cantosMeio =
                        {
                            new Vector2(0f, my), new Vector2(0f, -my),
                            new Vector2(-mx, 0f), new Vector2(mx, 0f)
                        };
                        cantos = cantosMeio;
                        for (int i = 0; i < 4; i++)
                        {
                            if (dirBg[i] != null)
                            {
                                dirBg[i].rectTransform.anchoredPosition = cantos[i];
                                dirBg[i].gameObject.SetActive(true);
                            }
                            if (dirLabels[i] != null)
                                dirLabels[i].gameObject.SetActive(true);
                        }
                        // Percentual do zoom no canto inferior direito
                        if (zoomBg != null)
                        {
                            float zx = r.width / 2f - 30f;
                            float zy = -r.height / 2f + 16f;
                            zoomBg.rectTransform.anchoredPosition = new Vector2(zx, zy);
                            zoomBg.gameObject.SetActive(true);
                            if (zoomLabel != null)
                                zoomLabel.text = Mathf.RoundToInt(currentZoom) + "%";
                        }
                    }

                    coordLabel.gameObject.SetActive(true);
                    coordLabel.canvasRenderer.cull = false;
                }
                catch { }
            }

            private static RawImage GetView(JadeMapPanel painel)
            {
                try
                {
                    if (offView < 0) return null;
                    IntPtr ptr = Native.ReadRef(painel.Pointer, offView);
                    if (ptr == IntPtr.Zero) return null;
                    var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                        .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(ptr);
                    return ob == null ? null : ob.Cast<RawImage>();
                }
                catch { return null; }
            }

            private static Vector3 ViewPos(JadeMapPanel painel)
            {
                try
                {
                    if (offView < 0) return Vector3.zero;
                    IntPtr ptr = Native.ReadRef(painel.Pointer, offView);
                    if (ptr == IntPtr.Zero) return Vector3.zero;
                    var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                        .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(ptr);
                    RawImage view = ob == null ? null : ob.Cast<RawImage>();
                    return view == null ? Vector3.zero : view.transform.position;
                }
                catch { return Vector3.zero; }
            }

            private static Vector2 ViewHalfSize(JadeMapPanel painel)
            {
                try
                {
                    if (offView < 0) return new Vector2(150f, 150f);
                    IntPtr ptr = Native.ReadRef(painel.Pointer, offView);
                    if (ptr == IntPtr.Zero) return new Vector2(150f, 150f);
                    var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                        .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(ptr);
                    RawImage view = ob == null ? null : ob.Cast<RawImage>();
                    if (view == null || view.rectTransform == null) return new Vector2(150f, 150f);
                    // Usar os cantos reais em pixels da tela (robusto a CanvasScaler)
                    var corners = new Vector3[4];
                    view.rectTransform.GetWorldCorners(corners);
                    float w = Mathf.Abs(corners[2].x - corners[0].x);
                    float h = Mathf.Abs(corners[2].y - corners[0].y);
                    if (w < 1f || h < 1f) return new Vector2(150f, 150f);
                    return new Vector2(w / 2f, h / 2f);
                }
                catch { return new Vector2(150f, 150f); }
            }
        }

        // ==================== PATCH JADECLIENTUI.LATEUPDATE (COORDS COM MAPA FECHADO) ====================
        [HarmonyPatch(typeof(JadeClientUI), "LateUpdate")]
        public static class ClientLateUpdatePatch
        {
            static void Postfix()
            {
                try
                {
                    if (mapPanel == null || coordLabel == null)
                    {
                        return;
                    }
                    if (mapPanel.IsOpen)
                    {
                        return;
                    }

                    string pos = MapUpdatePatch.ObterPosicao(mapPanel);
                    bool temPos = pos != null;
                    if (coordLabel.gameObject.activeSelf != temPos)
                    {
                        coordLabel.gameObject.SetActive(temPos);
                    }
                    foreach (var d in dirLabels) if (d != null && d.gameObject.activeSelf) d.gameObject.SetActive(false);
                    foreach (var b in dirBg) if (b != null && b.gameObject.activeSelf) b.gameObject.SetActive(false);
                    if (zoomBg != null && zoomBg.gameObject.activeSelf) zoomBg.gameObject.SetActive(false);

                    if (temPos)
                    {
                        if (coordLabel.text != pos)
                        {
                            coordLabel.text = pos;
                        }
                        if (coordLabel.rectTransform != null)
                        {
                            coordLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
                            coordLabel.rectTransform.anchorMax = new Vector2(0f, 1f);
                            coordLabel.rectTransform.pivot = new Vector2(0f, 1f);
                            coordLabel.alignment = TextAlignmentOptions.TopLeft;
                            coordLabel.rectTransform.anchoredPosition = new Vector2(3f, -3f);
                        }
                        coordLabel.canvasRenderer.cull = false;
                    }
                }
                catch { }
            }
        }

        // ==================== PATCH AFTERRENDER (REAFIRMA O ZOOM - ANTI-PISCADA) ====================
        [HarmonyPatch(typeof(JadeMapPanel), "AfterRender")]
        public static class AfterRenderPatch
        {
            static void Postfix(JadeMapPanel __instance)
            {
                try
                {
                    if (currentZoom >= 0 && offVisible >= 0)
                        Native.WriteFloat(__instance.Pointer + offVisible, 0, currentZoom);
                    // Reafirmar tambem no tamanho da camera do mapa (evita piscada em zoom alto)
                    try
                    {
                        if (currentZoom >= 0 && offView >= 0 && offMapCamera >= 0)
                        {
                            IntPtr camPtr = Native.ReadRef(__instance.Pointer, offMapCamera);
                            if (camPtr != IntPtr.Zero)
                            {
                                var ob = Il2CppInterop.Runtime.Runtime.Il2CppObjectPool
                                    .Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(camPtr);
                                var cam = ob == null ? null : ob.Cast<UnityEngine.Camera>();
                                if (cam != null) cam.orthographicSize = currentZoom;
                            }
                        }
                    }
                    catch { }
                    // Atualizar o % do zoom aqui tambem (garante que apareca)
                    if (zoomLabel != null && zoomBg != null && zoomBg.gameObject.activeSelf)
                        zoomLabel.text = Mathf.RoundToInt(currentZoom) + "%";
                }
                catch { }
            }
        }
    }
}
