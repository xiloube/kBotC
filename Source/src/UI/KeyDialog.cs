using System;
using System.Drawing;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>Keyboard input picker (+ Key button).</summary>
    public class KeyDialog : Form
    {
        private DarkComboBox combo;
        public string SelectedKey = "";

        public KeyDialog()
        {
            Text = "Keyboard input";
            Theme.StyleForm(this);
            Theme.ApplyAppIcon(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Theme.S(250), Theme.S(118));

            Label label = Theme.MakeLabel("Choose the key to press:");
            label.SetBounds(Theme.S(12), Theme.S(12), Theme.S(220), Theme.S(18));
            Controls.Add(label);

            combo = new DarkComboBox();
            combo.SetBounds(Theme.S(12), Theme.S(36), Theme.S(220), Theme.S(22));
            foreach (string k in KeyMap.SendKeys)
                combo.Items.Add(k);
            if (combo.Items.Count > 0)
                combo.SelectedIndex = 0;
            Controls.Add(combo);

            Button ok = Theme.MakeButton("OK", true);
            ok.SetBounds(Theme.S(12), Theme.S(76), Theme.S(80), Theme.S(26));
            ok.DialogResult = DialogResult.OK;
            ok.Click += OkClicked;
            Controls.Add(ok);

            Button cancel = Theme.MakeButton("Cancel", false);
            cancel.SetBounds(Theme.S(100), Theme.S(76), Theme.S(80), Theme.S(26));
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void OkClicked(object sender, EventArgs e)
        {
            SelectedKey = combo.SelectedItem == null ? "" : combo.SelectedItem.ToString();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
        }
    }
}
