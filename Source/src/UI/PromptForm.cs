using System;
using System.Drawing;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>Small dark input box (used for the repeat block loop count).</summary>
    public class PromptForm : Form
    {
        public string Value = "";
        private TextBox box;

        public PromptForm(string title, string text, string def)
        {
            Text = title;
            Theme.StyleForm(this);
            Theme.ApplyAppIcon(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Theme.S(430), Theme.S(160));

            Label label = Theme.MakeLabel(text);
            label.SetBounds(Theme.S(12), Theme.S(12), Theme.S(400), Theme.S(40));
            Controls.Add(label);

            box = Theme.MakeTextBox();
            box.SetBounds(Theme.S(12), Theme.S(60), Theme.S(400), Theme.S(24));
            box.Text = def ?? "";
            Controls.Add(box);

            Button ok = Theme.MakeButton("OK", true);
            ok.SetBounds(Theme.S(250), Theme.S(110), Theme.S(80), Theme.S(26));
            ok.DialogResult = DialogResult.OK;
            ok.Click += OkClicked;
            Controls.Add(ok);

            Button cancel = Theme.MakeButton("Cancel", false);
            cancel.SetBounds(Theme.S(336), Theme.S(110), Theme.S(80), Theme.S(26));
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
            box.SelectAll();
        }

        private void OkClicked(object sender, EventArgs e)
        {
            Value = box.Text.Trim();
        }

        public static string Show(IWin32Window owner, string title, string text, string def)
        {
            using (PromptForm f = new PromptForm(title, text, def))
            {
                if (f.ShowDialog(owner) == DialogResult.OK)
                    return f.Value;
            }
            return null;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
        }
    }
}
