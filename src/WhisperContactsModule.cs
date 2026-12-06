using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PackDoTio
{
    /// <summary>
    /// Seletor de destinatario do privado.
    /// - So aparece com o chat ABERTO e no canal PRIVADO (2).
    /// - Mostra todos os nomes que o usuario ja mandou privado nesta sessao.
    /// - Scroll do mouse troca o contato selecionado (amarelo); os demais ficam brancos.
    /// - O nome selecionado fica no campo do chat como "! Nome ".
    /// - Lista so em memoria (zera ao fechar o jogo).
    /// </summary>
    public static class WhisperContactsModule
    {
        private class Contato
        {
            public string Nome;
            public bool Online;
        }

        private const int MAX_POR_COLUNA = 5;
        private const int MAX_COLUNAS = 3;
        private const float ITEM_H = 15f;
        private const float COL_W = 80f;
        private static readonly List<Contato> contatos = new List<Contato>();
        private static readonly List<GameObject> itens = new List<GameObject>();
        private static readonly List<TextMeshProUGUI> itensTexto = new List<TextMeshProUGUI>();
        private static GameObject listaGo;
        private static JadeClientUI ui;
        private static string atual = "";
        private static int selecionado = -1;
        private static bool chatAberto;
        private static int offInput = -1, offBg = -1, offScroll = -1;
        private static float ultimoScroll = -10f;
        private static int framesLog = 0;
        private static int statusVersao = 0, ultimoStatus = -1;
        private static int ultimoTotal = -1, ultimoSel = -2, ultimoInicio = -1;
        private static readonly List<string> pendentes = new List<string>();
        private static SimpleMove sm;
        private static uint friendsRev = uint.MaxValue;
        private static object friendsView;

        private static void Dbg(string s) { MinimapZoomModule.Dbg("[Contatos] " + s); }

        private static TMP_InputField ObterInput()
        {
            try
            {
                if (ui == null) return null;
                if (offInput < 0) offInput = Native.Offset(typeof(JadeClientUI), "chatInput");
                IntPtr p = Native.ReadRef(ui.Pointer, offInput);
                if (p == IntPtr.Zero) return null;
                var ob = Il2CppObjectPool.Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(p);
                var inp = ob as TMP_InputField;
                if (inp == null && ob != null) { try { inp = ob.Cast<TMP_InputField>(); } catch { } }
                return inp;
            }
            catch { return null; }
        }

        // Usa o mecanismo do proprio jogo: SimpleMove.FriendsView / FriendsRevision
        private static void AtualizarFriends()
        {
            try
            {
                if (sm == null && ui != null)
                {
                    foreach (string campo in new[] { "local", "hudPlayer" })
                    {
                        try
                        {
                            int off = Native.Offset(typeof(JadeClientUI), campo);
                            if (off < 0) continue;
                            IntPtr p = Native.ReadRef(ui.Pointer, off);
                            if (p == IntPtr.Zero) continue;
                            var ob = Il2CppObjectPool.Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(p);
                            // tenta direto
                            var cand = ob as SimpleMove;
                            if (cand == null) { try { cand = ob.Cast<SimpleMove>(); } catch { } }
                            // tenta como GameObject e pega o componente
                            if (cand == null)
                            {
                                try
                                {
                                    var go = ob.Cast<GameObject>();
                                    if (go != null) cand = go.GetComponent<SimpleMove>();
                                }
                                catch { }
                            }
                            if (cand != null)
                            {
                                sm = cand;
                                Dbg("SimpleMove obtido via JadeClientUI." + campo + " isLocal=" + cand.isLocalPlayer);
                                break;
                            }
                        }
                        catch { }
                    }
                }
                if (sm == null)
                {
                    try
                    {
                        var todos = UnityEngine.Object.FindObjectsOfType<SimpleMove>();
                        if (todos != null)
                        {
                            foreach (var cand in todos)
                            {
                                if (cand != null && cand.isLocalPlayer) { sm = cand; break; }
                            }
                            if (sm == null && todos.Length > 0) sm = todos[0];
                        }
                    }
                    catch { }
                }
                if (sm == null) return;
                uint revU = sm.FriendsRevision;
                if (revU == friendsRev) return;
                friendsRev = revU;
                friendsView = sm.FriendsView;
                Dbg("FriendsView atualizado rev=" + revU + " tipo=" +
                    (friendsView == null ? "null" : friendsView.GetType().Name));
                if (friendsView is System.Collections.IEnumerable en)
                {
                    int c = 0;
                    foreach (var fv in en)
                    {
                        if (c >= 5) break;
                        c++;
                        var ft = fv == null ? null : fv.GetType();
                        object nm = ft?.GetProperty("name")?.GetValue(fv) ?? ft?.GetField("name")?.GetValue(fv);
                        object on = ft?.GetProperty("online")?.GetValue(fv) ?? ft?.GetField("online")?.GetValue(fv);
                        Dbg("  fv " + c + " nome=" + (nm ?? "?") + " online=" + (on ?? "?"));
                    }
                    if (c == 0) Dbg("  FriendsView VAZIO");
                }
            }
            catch { }
        }

        // consulta a lista de amigos do jogo: estado online
        private static bool StatusNoJogo(string nome, out bool online)
        {
            online = false;
            try
            {
                AtualizarFriends();
                if (friendsView != null)
                {
                    foreach (var fv in (System.Collections.IEnumerable)friendsView)
                    {
                        if (fv == null) continue;
                        var ft = fv.GetType();
                        string nm = ft.GetProperty("name")?.GetValue(fv) as string
                                    ?? ft.GetField("name")?.GetValue(fv) as string;
                        if (string.IsNullOrEmpty(nm)) continue;
                        if (string.Equals(nm.Trim(), nome.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            object on = ft.GetProperty("online")?.GetValue(fv)
                                        ?? ft.GetField("online")?.GetValue(fv);
                            online = on is bool b && b;
                            return true;
                        }
                    }
                    return false;
                }

                // fallback: painel de amigos (se o SimpleMove ainda nao existe)
                if (ui == null) return false;
                int offFp = Native.Offset(typeof(JadeClientUI), "friendsPanel");
                IntPtr p = Native.ReadRef(ui.Pointer, offFp);
                if (p == IntPtr.Zero) return false;
                var ob = Il2CppObjectPool.Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(p);
                var fp = ob.Cast<JadeFriendsPanel>();
                if (fp == null || fp.names == null || fp.states == null) return false;
                int n = Math.Min(fp.names.Count, fp.states.Count);
                for (int i = 0; i < n; i++)
                {
                    string nm = fp.names[i] == null ? "" : fp.names[i].text;
                    if (string.IsNullOrEmpty(nm) || nm == "Charactername") continue;
                    if (string.Equals(nm.Trim(), nome.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        string st = fp.states[i] == null ? "" : fp.states[i].text;
                        online = string.Equals(st, "Online", StringComparison.OrdinalIgnoreCase);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static TextMeshProUGUI NovoTexto(string nome, GameObject parent, float tam)
        {
            GameObject go = new GameObject(nome);
            go.transform.SetParent(parent.transform, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
            t.fontSize = tam;
            t.alignment = TextAlignmentOptions.Left;
            t.raycastTarget = false;
            t.canvasRenderer.cull = false;
            return t;
        }

        private static void Criar()
        {
            if (listaGo != null) return;
            try
            {
                GameObject canvasGo = new GameObject("PackWhisperCanvas");
                UnityEngine.Object.DontDestroyOnLoad(canvasGo);
                var cv = canvasGo.AddComponent<Canvas>();
                cv.renderMode = RenderMode.ScreenSpaceOverlay;
                cv.sortingOrder = 10000;
                canvasGo.AddComponent<GraphicRaycaster>();

                listaGo = new GameObject("PackWhisperLista");
                listaGo.transform.SetParent(canvasGo.transform, false);
                listaGo.AddComponent<RectTransform>();
                var limg = listaGo.AddComponent<Image>();
                limg.color = new Color(0.03f, 0.03f, 0.03f, 0.82f);
                limg.raycastTarget = false;
                listaGo.GetComponent<RectTransform>().pivot = new Vector2(0f, 1f);
                listaGo.GetComponent<RectTransform>().sizeDelta = new Vector2(COL_W, 26f);
                listaGo.SetActive(false);
                Dbg("UI CRIADA");
            }
            catch (Exception e) { Dbg("ERRO Criar: " + e.Message); }
        }

        private static void Reposicionar()
        {
            try
            {
                if (ui == null || listaGo == null) return;
                float ix = -1f, topo = -1f;
                string fonte = "";

                // 1) tenta o ScrollRect do chat (area das mensagens)
                try
                {
                    if (offScroll < 0) offScroll = Native.Offset(typeof(JadeClientUI), "chatScroll");
                    IntPtr sp = Native.ReadRef(ui.Pointer, offScroll);
                    if (sp != IntPtr.Zero)
                    {
                        var sob = Il2CppObjectPool.Get<Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase>(sp);
                        var sr = sob as ScrollRect;
                        if (sr == null) { try { sr = sob.Cast<ScrollRect>(); } catch { } }
                        if (sr != null)
                        {
                            var rt = sr.GetComponent<RectTransform>();
                            if (rt != null)
                            {
                                var c = new Vector3[4];
                                rt.GetWorldCorners(c);
                                float minX = Mathf.Min(Mathf.Min(c[0].x, c[1].x), Mathf.Min(c[2].x, c[3].x));
                                float minY = Mathf.Min(Mathf.Min(c[0].y, c[1].y), Mathf.Min(c[2].y, c[3].y));
                                float maxY = Mathf.Max(Mathf.Max(c[0].y, c[1].y), Mathf.Max(c[2].y, c[3].y));
                                if (maxY - minY > 10f)
                                {
                                    ix = minX + 12f;
                                    topo = minY - 30f; // abaixo do log + altura do input
                                    fonte = "scroll";
                                }
                            }
                        }
                    }
                }
                catch { }

                // 2) fallback proporcional a tela (logo abaixo do painel do chat)
                if (ix < 0f)
                {
                    ix = Screen.width * 0.006f;
                    topo = Screen.height * 0.095f;
                    fonte = "tela";
                }

                listaGo.transform.position = new Vector3(ix, topo, 0f);
                listaGo.transform.SetAsLastSibling();
                if (framesLog++ % 120 == 0)
                {
                    Vector2 tela = RectTransformUtility.WorldToScreenPoint(null, listaGo.transform.position);
                    Dbg("pos fonte=" + fonte + " x=" + ix + " topo=" + topo +
                        " tela=" + tela + " screen=" + Screen.width + "x" + Screen.height +
                        " altura=" + listaGo.GetComponent<RectTransform>().rect.height);
                }
            }
            catch { }
        }

        private static float LerScroll()
        {
            float s = 0f;
            try
            {
                var inputType = Type.GetType("UnityEngine.Input, UnityEngine.CoreModule");
                var prop = inputType?.GetProperty("mouseScrollDelta",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                var v = prop?.GetValue(null);
                if (v is Vector2 vec) s = vec.y;
            }
            catch { }
            if (Mathf.Abs(s) < 0.01f)
            {
                try
                {
                    var mouseType = Type.GetType("UnityEngine.InputSystem.Mouse, Unity.InputSystem");
                    var current = mouseType?.GetProperty("current")?.GetValue(null);
                    var scrollProp = current?.GetType().GetProperty("scroll");
                    var ctrl = scrollProp?.GetValue(current);
                    var read = ctrl?.GetType().GetMethod("ReadValue");
                    var v = read?.Invoke(ctrl, null);
                    if (v is Vector2 vec) s = vec.y;
                }
                catch { }
            }
            return s;
        }

        private static void MontarLista()
        {
            if (listaGo == null) return;
            int total = contatos.Count;
            if (total == 0)
            {
                listaGo.SetActive(false);
                return;
            }

            // janela ao redor do selecionado (ate 18 nomes / 3 colunas)
            int maxVis = MAX_POR_COLUNA * MAX_COLUNAS;
            int inicio = 0;
            if (total > maxVis)
            {
                inicio = selecionado - (maxVis / 2);
                if (inicio < 0) inicio = 0;
                if (inicio > total - maxVis) inicio = total - maxVis;
            }
            int vis = Math.Min(total - inicio, maxVis);
            // so reconstruir quando a lista realmente mudou
            if (total == ultimoTotal && selecionado == ultimoSel && inicio == ultimoInicio &&
                statusVersao == ultimoStatus)
                return;
            ultimoTotal = total;
            ultimoSel = selecionado;
            ultimoInicio = inicio;
            ultimoStatus = statusVersao;

            foreach (var g in itens) { try { UnityEngine.Object.Destroy(g); } catch { } }
            itens.Clear();
            itensTexto.Clear();

            int colunas = (vis + MAX_POR_COLUNA - 1) / MAX_POR_COLUNA;
            int linhas = Math.Min(vis, MAX_POR_COLUNA);

            for (int j = 0; j < vis; j++)
            {
                int i = inicio + j;
                var c = contatos[i];
                int col = j / MAX_POR_COLUNA;
                int row = j % MAX_POR_COLUNA;

                GameObject go = new GameObject("Contato_" + c.Nome);
                go.transform.SetParent(listaGo.transform, false);
                var imgItem = go.AddComponent<Image>(); // garante o RectTransform
                imgItem.color = new Color(0f, 0f, 0f, 0f);
                imgItem.raycastTarget = false;
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(1f + col * (COL_W + 4f), -1f - row * ITEM_H);
                rt.sizeDelta = new Vector2(COL_W - 2f, ITEM_H);

                var t = NovoTexto("Nome", go, 11);
                t.text = c.Nome;
                bool sel = (i == selecionado);
                if (sel) t.color = new Color(1f, 0.92f, 0.2f, 1f);          // amarelo
                else if (c.Online) t.color = new Color(0.95f, 0.95f, 0.95f, 1f); // branco
                else t.color = new Color(0.55f, 0.55f, 0.55f, 1f);          // offline mais escuro
                t.enableWordWrapping = false;
                t.overflowMode = TextOverflowModes.Overflow;

                var trt = t.rectTransform;
                trt.anchorMin = Vector2.zero;
                trt.anchorMax = Vector2.one;
                trt.offsetMin = new Vector2(4f, 0f);
                trt.offsetMax = new Vector2(-1f, 0f);

                itens.Add(go);
                itensTexto.Add(t);
            }

            float w = colunas * (COL_W + 4f) - 4f;
            float h = linhas * ITEM_H + 2f;
            listaGo.GetComponent<RectTransform>().sizeDelta = new Vector2(w, h);
            Dbg("lista montada: total=" + total + " sel=" + selecionado +
                " inicio=" + inicio + " colunas=" + colunas);
        }

        private static void AplicarSelecaoNoCampo()
        {
            try
            {
                if (selecionado < 0 || selecionado >= contatos.Count) return;
                string nome = contatos[selecionado].Nome;
                atual = nome;

                var input = ObterInput();
                if (input != null)
                {
                    string txt = input.text ?? "";
                    string msg = "";
                    if (txt.StartsWith("! ", StringComparison.Ordinal))
                    {
                        int sp = txt.IndexOf(' ', 2);
                        if (sp >= 0) msg = txt.Substring(sp + 1);
                    }
                    string novo = "! " + nome + " " + msg;
                    ChatShortcutsModule.SetSemEvento(input, novo);
                    input.caretPosition = novo.Length;
                    input.MoveTextEnd(false);
                }
                ChatShortcutsModule.DefinirDestinatario(nome);
                Dbg("scroll selecionou: '" + nome + "' (" + (selecionado + 1) + "/" + contatos.Count + ")");
            }
            catch (Exception e) { Dbg("ERRO selecao: " + e.Message); }
        }

        // chamado a cada frame pelo ChatModule.LateUpdate
        public static void Tick(JadeClientUI inst)
        {
            try
            {
                ui = inst;
                if (listaGo == null) Criar();
                if (listaGo == null) return;

                int canal = ChatShortcutsModule.LerCanal(inst);
                bool mostrar = chatAberto && canal == 2 && contatos.Count > 0;
                if (listaGo.activeSelf != mostrar) listaGo.SetActive(mostrar);
                if (!mostrar) return;

                // usa o mecanismo do jogo: atualiza quando o FriendsRevision muda
                uint revAntes = friendsRev;
                AtualizarFriends();
                if (friendsRev != revAntes) AtualizarStatus();

                Reposicionar();

                // scroll troca o contato selecionado
                float s = LerScroll();
                if (Mathf.Abs(s) >= 0.3f && Time.unscaledTime - ultimoScroll > 0.12f)
                {
                    ultimoScroll = Time.unscaledTime;
                    if (s > 0f) selecionado--;
                    else selecionado++;
                    if (selecionado < 0) selecionado = contatos.Count - 1;
                    if (selecionado >= contatos.Count) selecionado = 0;
                    AplicarSelecaoNoCampo();
                }

                MontarLista();
            }
            catch { }
        }

        public static void ChatAberto(bool aberto)
        {
            chatAberto = aberto;
            if (!aberto && listaGo != null) listaGo.SetActive(false);
        }

        public static JadeClientUI ObterUI() { return ui; }

        // true quando o jogador local ja entrou no mundo (hudPlayer existe).
        // usado para esconder os paineis de login.
        public static bool EmMundo()
        {
            try
            {
                if (ui == null) return false;
                int off = Native.Offset(typeof(JadeClientUI), "hudPlayer");
                if (off < 0) return false;
                return Native.ReadRef(ui.Pointer, off) != IntPtr.Zero;
            }
            catch { return false; }
        }

        // chamado quando o usuario digita "! Nome ..." (nao adiciona ainda)
        public static void Destinatario(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome)) return;
            atual = nome;
            bool online;
            if (StatusNoJogo(nome, out online))
            {
                int idx = contatos.FindIndex(x => string.Equals(x.Nome, nome, StringComparison.OrdinalIgnoreCase));
                if (idx < 0)
                {
                    contatos.Add(new Contato { Nome = nome, Online = online });
                    selecionado = contatos.Count - 1;
                    Dbg("contato salvo (lista de amigos): '" + nome + "' online=" + online);
                }
                else
                {
                    contatos[idx].Online = online;
                    selecionado = idx;
                }
            }
        }

        // chamado no ENVIO: adiciona otimista; se o servidor recusar, RemoverInvalido()
        public static void RegistrarEnvio(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome)) return;
            atual = nome;
            int idx = contatos.FindIndex(x => string.Equals(x.Nome, nome, StringComparison.OrdinalIgnoreCase));
            if (idx < 0)
            {
                contatos.Add(new Contato { Nome = nome, Online = true });
                selecionado = contatos.Count - 1;
                Dbg("contato adicionado no envio: '" + nome + "' total=" + contatos.Count);
            }
            else selecionado = idx;

            pendentes.RemoveAll(x => string.Equals(x, nome, StringComparison.OrdinalIgnoreCase));
            pendentes.Add(nome);
        }

        // o servidor respondeu "offline or was not found" / "is not online"
        public static void RemoverInvalido()
        {
            try
            {
                if (pendentes.Count == 0) return;
                string nome = pendentes[pendentes.Count - 1];
                pendentes.RemoveAt(pendentes.Count - 1);
                int idx = contatos.FindIndex(x => string.Equals(x.Nome, nome, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    contatos.RemoveAt(idx);
                    if (selecionado >= contatos.Count) selecionado = contatos.Count - 1;
                    if (string.Equals(atual, nome, StringComparison.OrdinalIgnoreCase)) atual = "";
                    Dbg("contato removido (servidor recusou): '" + nome + "'");
                }
            }
            catch { }
        }

        // Atualiza online/offline de quem ja esta na lista (nao remove)
        private static void AtualizarStatus()
        {
            bool mudou = false;
            foreach (var c in contatos)
            {
                bool on;
                if (StatusNoJogo(c.Nome, out on) && c.Online != on)
                {
                    c.Online = on;
                    mudou = true;
                }
            }
            if (mudou)
            {
                statusVersao++;
                Dbg("status atualizado, versao=" + statusVersao);
            }
        }
    }
}