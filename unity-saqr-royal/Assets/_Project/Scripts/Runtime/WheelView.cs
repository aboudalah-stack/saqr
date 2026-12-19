using SaqrRoyal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SaqrRoyal.Game
{
    /// <summary>The lucky wheel: 12 sections like the Saqr wheel, 3 spins a day. The server picks the prize; the wheel turns to it.</summary>
    public sealed class WheelView : MonoBehaviour
    {
        private static WheelView _inst;
        private RectTransform _root, _wheel;
        private Text _left, _result;
        private Button _spin;
        private bool _spinning;
        private float _t, _dur, _fromAngle, _toAngle;
        private SaqrReward _pending;

        private static readonly Color[] Colors =
        {
            new Color(0.85f, 0.65f, 0.10f), new Color(0.55f, 0.20f, 0.75f), new Color(0.80f, 0.15f, 0.30f), new Color(0.15f, 0.45f, 0.85f),
        };

        public static void Show()
        {
            if (_inst == null)
            {
                var go = new GameObject("Wheel");
                _inst = go.AddComponent<WheelView>();
                _inst.Build(App.Instance.Overlay);
            }
            _inst._root.gameObject.SetActive(true);
            _inst._root.SetAsLastSibling();
            _inst._result.text = "";
            _inst.LoadStatus();
        }

        private void Build(Transform overlay)
        {
            _root = Ui.Modal(overlay, "WheelModal", new Vector2(1100, 960));
            transform.SetParent(_root, false);
            var panel = (RectTransform)_root.Find("Panel");
            var title = Ui.Box("Title", panel, new Vector2(0.5f, 1), new Vector2(0, -55), new Vector2(900, 70));
            Ui.Label(title, "دولاب الحظ", 52, Ui.Gold, TextAnchor.MiddleCenter, true);

            var holder = Ui.Box("Holder", panel, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(620, 620));
            var rim = holder.gameObject.AddComponent<Image>();
            rim.sprite = Ui.Circle; rim.color = Ui.Gold;
            _wheel = Ui.Box("Wheel", holder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(590, 590));
            int n = SaqrReward.WheelLabels.Length;
            for (int i = 0; i < n; i++)
            {
                // a wedge is a radial-filled circle covering 1/12, turned so section 0 sits on top
                var w = Ui.Image(_wheel, Colors[i % Colors.Length], Ui.Circle, false, "Wedge" + i);
                w.type = Image.Type.Filled; w.fillMethod = Image.FillMethod.Radial360; w.fillOrigin = 2; w.fillClockwise = true;
                w.fillAmount = 1f / n;
                w.rectTransform.localRotation = Quaternion.Euler(0, 0, -(i - 0.5f) * 360f / n);
                var lab = Ui.Box("Label" + i, _wheel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 50));
                float a = (90f - i * 360f / n) * Mathf.Deg2Rad;
                lab.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 215f;
                lab.localRotation = Quaternion.Euler(0, 0, -i * 360f / n);
                Ui.Label(lab, SaqrReward.WheelLabels[i], 34, Color.white, TextAnchor.MiddleCenter, true);
            }
            var hub = Ui.Box("Hub", holder, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 120));
            var hi = hub.gameObject.AddComponent<Image>();
            hi.sprite = Ui.Circle; hi.color = Ui.NightDeep;
            Ui.Label(hub, "S", 60, Ui.Gold, TextAnchor.MiddleCenter, true);
            // pointer: a red diamond over the top of the wheel
            var pointer = Ui.Box("Pointer", holder, new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(54, 54));
            pointer.localRotation = Quaternion.Euler(0, 0, 45);
            var pi = pointer.gameObject.AddComponent<Image>();
            pi.color = Color.white;
            var pr = Ui.Image(pointer, Ui.Red);
            Ui.Stretch(pr.rectTransform, 5);

            var left = Ui.Box("Left", panel, new Vector2(0.5f, 0), new Vector2(-260, 150), new Vector2(400, 50));
            _left = Ui.Label(left, "", 32, Ui.TextDim);
            var res = Ui.Box("Result", panel, new Vector2(0.5f, 0), new Vector2(0, 205), new Vector2(900, 60));
            _result = Ui.Label(res, "", 40, Ui.Gold, TextAnchor.MiddleCenter, true);
            _spin = Ui.Button(panel, "لفّ", new Vector2(0.5f, 0), new Vector2(150, 80), new Vector2(260, 100), Spin, Ui.Style.Gold, 44);
            Ui.Button(panel, "سكّر", new Vector2(0.5f, 0), new Vector2(-150, 80), new Vector2(260, 100), Hide, Ui.Style.Purple, 38);
        }

        private void LoadStatus()
        {
            App.Instance.Run(async () =>
            {
                var d = MiniJson.Obj(await App.Instance.Api.Rpc("wheel_status"));
                int left = MiniJson.IntOrNull(d, "left") ?? 0;
                Ui.Set(_left, "باقيلك " + left + " لفّات اليوم");
                _spin.interactable = left > 0 && !_spinning;
            });
        }

        private void Spin()
        {
            if (_spinning) return;
            _spinning = true;
            _spin.interactable = false;
            Ui.Set(_result, "");
            App.Instance.Run(async () =>
            {
                try
                {
                    var r = await App.Instance.Api.SpinWheel();
                    if (r == null || r.Segment < 0) { _spinning = false; LoadStatus(); return; }
                    int n = SaqrReward.WheelLabels.Length;
                    _pending = r;
                    _fromAngle = _wheel.localEulerAngles.z;
                    // the wheel turns several full times and stops with the won section under the pointer
                    float target = r.Segment * 360f / n;
                    float delta = ((target - _fromAngle) % 360f + 360f) % 360f;
                    _toAngle = _fromAngle + delta + 360f * 5;
                    _t = 0; _dur = 4f;
                }
                catch { _spinning = false; LoadStatus(); throw; }
            });
        }

        private void Update()
        {
            if (!_spinning || _pending == null) return;
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / _dur);
            float e = 1 - Mathf.Pow(1 - k, 3);
            float before = _wheel.localEulerAngles.z;
            _wheel.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(_fromAngle, _toAngle, e));
            if (Mathf.FloorToInt(before / 30f) != Mathf.FloorToInt(_wheel.localEulerAngles.z / 30f)) Sfx.Play(Sfx.Tick, 0.5f);
            if (k >= 1)
            {
                var r = _pending;
                _pending = null;
                _spinning = false;
                Sfx.Play(Sfx.Win);
                string prize = r.Amount > 0 ? Coins.Short(r.Amount) + " كوينز" : r.Kicks > 0 ? r.Kicks + " طرد" : r.Voices > 0 ? r.Voices + " رسالة صوت" : "";
                Ui.Set(_result, "ربحت " + prize);
                LoadStatus();
            }
        }

        private void Hide()
        {
            if (_spinning) return;
            _root.gameObject.SetActive(false);
        }
    }
}
