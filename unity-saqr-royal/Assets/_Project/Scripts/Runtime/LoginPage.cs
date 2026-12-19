using UnityEngine;

namespace SaqrRoyal.Game
{
    /// <summary>First screen: the logo and the three ways in (guest, Facebook, Google) with Saqr accounts.</summary>
    public sealed class LoginPage : Page
    {
        public override void Build(RectTransform root)
        {
            var logo = Ui.Box("Logo", root, new Vector2(0.5f, 0.5f), new Vector2(0, 250), new Vector2(1200, 300));
            var logoImg = logo.gameObject.AddComponent<UnityEngine.UI.Image>();
            logoImg.color = new Color(0, 0, 0, 0);
            if (Ui.UseArt(logoImg, "logo")) logoImg.preserveAspect = true;
            else Ui.Label(logo, Theme.AppName, 150, Ui.Gold, TextAnchor.MiddleCenter, true);
            var sub = Ui.Box("Sub", root, new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1400, 70));
            Ui.Label(sub, Theme.PokerName + "  ·  " + Theme.PirateName, 46, Ui.TextDim, TextAnchor.MiddleCenter);

            Ui.Button(root, "دخول كضيف", new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(620, 110), () => App.Run(async () =>
            {
                App.ShowBusy(true);
                try { await Api.SignInGuest(); }
                finally { App.ShowBusy(false); }
                await App.EnterGame();
            }), Ui.Style.Gold, 46);
            Ui.Button(root, "فيسبوك", new Vector2(0.5f, 0.5f), new Vector2(-165, -200), new Vector2(300, 100), () => Api.SignInWithProvider("facebook"), Ui.Style.Blue, 40);
            Ui.Button(root, "غوغل", new Vector2(0.5f, 0.5f), new Vector2(165, -200), new Vector2(300, 100), () => Api.SignInWithProvider("google"), Ui.Style.Dark, 40);

            var note = Ui.Box("Note", root, new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(1600, 80));
            Ui.Label(note, "نفس حسابك ونفس كوينزك بلعبة صقر. لعبة للتسلية، الكوينز ما إلها قيمة حقيقية.", 30, Ui.TextDim);
        }
    }
}
