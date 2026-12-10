using System;
using System.Drawing;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>Small dark dialog: an information box with OK, or a Yes/No confirmation.</summary>
    public class InfoForm : Form
    {
        private Label message;
        private Button ok;
        private Button cancel;

        public InfoForm(string title, string text) : this(title, text, false)
        {
        }

        public InfoForm(string title, string text, bool confirm)
        {
            Text = title;
            Theme.StyleForm(this);
            Theme.ApplyAppIcon(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;

            if (confirm)
            {
                // Compact Yes/No box.
                ClientSize = new Size(Theme.S(360), Theme.S(150));
                message = Theme.MakeLabel(text);
                message.Font = Theme.Ui(9f);
                message.SetBounds(Theme.S(14), Theme.S(12), Theme.S(332), Theme.S(84));
                Controls.Add(message);

                ok = Theme.MakeButton("Yes", true);
                ok.SetBounds(Theme.S(174), Theme.S(106), Theme.S(80), Theme.S(28));
                ok.DialogResult = DialogResult.OK;
                Controls.Add(ok);

                cancel = Theme.MakeButton("No", false);
                cancel.SetBounds(Theme.S(262), Theme.S(106), Theme.S(80), Theme.S(28));
                cancel.DialogResult = DialogResult.Cancel;
                Controls.Add(cancel);
                CancelButton = cancel;
                AcceptButton = ok;
                return;
            }

            ClientSize = new Size(Theme.S(460), Theme.S(190));

            message = Theme.MakeLabel(text);
            message.Font = Theme.Ui(9f);
            message.SetBounds(Theme.S(16), Theme.S(14), Theme.S(428), Theme.S(120));
            Controls.Add(message);

            ok = Theme.MakeButton("OK", true);
            ok.SetBounds(Theme.S(360), Theme.S(146), Theme.S(84), Theme.S(28));
            ok.DialogResult = DialogResult.OK;
            Controls.Add(ok);
            CancelButton = ok;
            AcceptButton = ok;
        }

        public static void ShowInfo(IWin32Window owner, string title, string text)
        {
            using (InfoForm f = new InfoForm(title, text))
                f.ShowDialog(owner);
        }

        /// <summary>Yes/No confirmation. Returns true when the user pressed Yes.</summary>
        public static bool Confirm(IWin32Window owner, string title, string text)
        {
            using (InfoForm f = new InfoForm(title, text, true))
                return f.ShowDialog(owner) == DialogResult.OK;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
        }
    }
}
