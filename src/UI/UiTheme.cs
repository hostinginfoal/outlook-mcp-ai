using System.Drawing;
using System.Windows.Forms;

namespace InfoalMcpAi.UI
{
    internal static class UiTheme
    {
        public static readonly Color PageBg = Color.FromArgb(241, 245, 249);
        public static readonly Color CardBg = Color.White;
        public static readonly Color SurfaceAlt = Color.FromArgb(248, 250, 252);
        public static readonly Color BorderColor = Color.FromArgb(203, 213, 225);
        public static readonly Color TextMain = Color.FromArgb(15, 23, 42);
        public static readonly Color TextMuted = Color.FromArgb(71, 85, 105);
        public static readonly Color PrimaryBlue = Color.FromArgb(37, 99, 235);
        public static readonly Color OkBg = Color.FromArgb(220, 252, 231);
        public static readonly Color OkText = Color.FromArgb(22, 101, 52);
        public static readonly Color WarnBg = Color.FromArgb(254, 243, 199);
        public static readonly Color WarnText = Color.FromArgb(146, 64, 14);
        public static readonly Color ErrBg = Color.FromArgb(254, 226, 226);
        public static readonly Color ErrText = Color.FromArgb(153, 27, 27);

        public static Font RegularFont(float size)
        {
            return new Font("Segoe UI", size, FontStyle.Regular);
        }

        public static Font BoldFont(float size)
        {
            return new Font("Segoe UI", size, FontStyle.Bold);
        }

        public static void StylePrimaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = PrimaryBlue;
            btn.ForeColor = Color.White;
            btn.Font = BoldFont(9.5f);
            btn.Cursor = Cursors.Hand;
        }

        public static void StyleSecondaryButton(Button btn)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderColor = BorderColor;
            btn.FlatAppearance.BorderSize = 1;
            btn.BackColor = SurfaceAlt;
            btn.ForeColor = TextMain;
            btn.Font = BoldFont(9f);
            btn.Cursor = Cursors.Hand;
        }

        public static Panel CreateCardPanel(int width)
        {
            Panel p = new Panel();
            p.Width = width;
            p.BackColor = CardBg;
            p.BorderStyle = BorderStyle.FixedSingle;
            p.Padding = new Padding(14);
            return p;
        }
    }
}
