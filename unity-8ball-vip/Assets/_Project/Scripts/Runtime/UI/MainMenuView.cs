using System;
using PoolVip.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PoolVip.Game
{
    /// <summary>Start screen: practice against the computer, two players on one phone, online (next stage).</summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        public event Action<PoolAI.Level> PlayComputer;
        public event Action PlayLocal;
        public event Action PlayOnline;

        private Canvas _canvas;
        private PoolAI.Level _level = PoolAI.Level.Medium;
        private readonly Button[] _levelButtons = new Button[4];
        private Button _onlineButton;
        private Text _onlineLabel;

        public static MainMenuView Build()
        {
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.CreateCanvas("MainMenu", 20);
            var view = canvas.gameObject.AddComponent<MainMenuView>();
            view._canvas = canvas;
            view.BuildLayout();
            return view;
        }

        private void BuildLayout()
        {
            Transform root = _canvas.transform;
            var bg = UIFactory.Image(root, "Backdrop", new Color(0, 0, 0, 0.62f), null, true);
            bg.raycastTarget = true;

            var title = UIFactory.Anchored("Title", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(1400, 160));
            UIFactory.Label(title, "8 BALL POOL", 120, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            var vip = UIFactory.Anchored("Vip", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -225), new Vector2(600, 90));
            var vipFrame = vip.gameObject.AddComponent<Image>();
            vipFrame.sprite = UIFactory.Rounded;
            vipFrame.type = Image.Type.Sliced;
            vipFrame.color = UIFactory.Gold;
            var vipFill = UIFactory.Image(vip, "Fill", UIFactory.PanelSolid, UIFactory.Rounded);
            ((RectTransform)vipFill.transform).offsetMin = new Vector2(3, 3);
            ((RectTransform)vipFill.transform).offsetMax = new Vector2(-3, -3);
            UIFactory.Label(vip, "V I P", 64, UIFactory.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);

            UIFactory.Button(root, "PLAY VS COMPUTER", new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(760, 130),
                () => PlayComputer?.Invoke(_level), true, 50);

            // Difficulty row
            string[] names = { "EASY", "MEDIUM", "HARD", "PRO" };
            for (int i = 0; i < 4; i++)
            {
                var lvl = (PoolAI.Level)i;
                _levelButtons[i] = UIFactory.Button(root, names[i], new Vector2(0.5f, 0.5f), new Vector2(-285 + i * 190, -20), new Vector2(175, 70),
                    () => SelectLevel(lvl), false, 30);
            }

            UIFactory.Button(root, "2 PLAYERS - SAME PHONE", new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(760, 120),
                () => PlayLocal?.Invoke(), false, 44);
            _onlineButton = UIFactory.Button(root, "PLAY ONLINE WITH FRIENDS", new Vector2(0.5f, 0.5f), new Vector2(0, -280), new Vector2(760, 120),
                () => PlayOnline?.Invoke(), false, 44);
            _onlineLabel = _onlineButton.GetComponentInChildren<Text>();

            var footer = UIFactory.Anchored("Footer", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1400, 50));
            UIFactory.Label(footer, "Saqr Games", 28, new Color(UIFactory.Gold.r, UIFactory.Gold.g, UIFactory.Gold.b, 0.7f));

            SelectLevel(_level);
        }

        public void SetOnlineAvailable(bool available, string label = null)
        {
            _onlineButton.interactable = available;
            if (label != null) _onlineLabel.text = label;
        }

        private void SelectLevel(PoolAI.Level level)
        {
            _level = level;
            for (int i = 0; i < 4; i++)
            {
                var img = _levelButtons[i].targetGraphic as Image;
                if (img != null) img.color = i == (int)level ? UIFactory.GoldBright : new Color(0.35f, 0.3f, 0.2f);
            }
        }

        public void SetVisible(bool v) => _canvas.gameObject.SetActive(v);
    }
}
