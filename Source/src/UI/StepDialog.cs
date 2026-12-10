using System;
using System.Drawing;
using System.Windows.Forms;

namespace kBot
{
    /// <summary>The "Edit step" dialog: change a step's type, coordinates, wait, random extra and repeat range.</summary>
    public class StepDialog : Form
    {
        private Label infoLabel;
        private DarkComboBox typeCombo;
        private Label xLabel, yLabel, x2Label, y2Label, waitLabel, msLabel, repeatLabel, toLabel;
        private TextBox xBox, yBox, x2Box, y2Box, waitBox, rndMaxBox, repeatBox, repeatMaxBox;
        private Label matchLabel, matchPct, clickLabel, offXLabel, offYLabel;
        private TextBox matchBox, offXBox, offYBox;
        private DarkComboBox clickCombo;
        private PictureBox previewBox;
        private Label previewLabel;
        private Bitmap previewImage;
        private Button rndBtn, okBtn, cancelBtn;
        private bool rndOn;

        public string StepType = "";
        public int XVal, YVal, X2Val, Y2Val;
        public string DelaySpec = "0";
        public int RepeatVal = 1;
        public int RepeatMaxVal = 1;
        public int MatchVal = 90;
        public string OffsetSpec = "c";

        public StepDialog(Step s, int index)
        {
            Text = "Edit step";
            Theme.StyleForm(this);
            Theme.ApplyAppIcon(this);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(Theme.S(320), Theme.S(220));

            infoLabel = Theme.MakeLabel("Step #" + index + "  (" + s.Type + ")");
            infoLabel.SetBounds(Theme.S(12), Theme.S(8), Theme.S(300), Theme.S(18));
            Controls.Add(infoLabel);

            Label typeLabel = Theme.MakeLabel("Type:");
            typeLabel.SetBounds(Theme.S(12), Theme.S(36), Theme.S(30), Theme.S(20));
            Controls.Add(typeLabel);

            typeCombo = new DarkComboBox();
            typeCombo.SetBounds(Theme.S(48), Theme.S(34), Theme.S(150), Theme.S(22));
            typeCombo.Items.AddRange(StepUtil.EditorTypes);
            typeCombo.SelectedIndexChanged += TypeChanged;
            Controls.Add(typeCombo);

            xLabel = MakeFieldLabel("X:", 12, 64);
            xBox = MakeFieldBox(34, 62);
            yLabel = MakeFieldLabel("Y:", 106, 64);
            yBox = MakeFieldBox(128, 62);
            x2Label = MakeFieldLabel("X2:", 12, 92);
            x2Box = MakeFieldBox(34, 90);
            y2Label = MakeFieldLabel("Y2:", 106, 92);
            y2Box = MakeFieldBox(128, 90);

            matchLabel = MakeFieldLabel("Match:", 12, 0);
            matchBox = MakeFieldBox(58, 0);
            matchBox.Width = Theme.S(40);
            matchPct = Theme.MakeLabel("%");
            matchPct.SetBounds(Theme.S(102), 0, Theme.S(16), Theme.S(20));
            Controls.Add(matchPct);

            clickLabel = MakeFieldLabel("Click:", 130, 0);
            clickCombo = new DarkComboBox();
            clickCombo.SetBounds(Theme.S(58), 0, Theme.S(90), Theme.S(22));
            clickCombo.Items.AddRange(new string[] { "Center", "Top-left", "Custom" });
            clickCombo.SelectedIndex = 0;
            clickCombo.SelectedIndexChanged += delegate { UpdateOffsetEnabled(); };
            Controls.Add(clickCombo);
            offXLabel = MakeFieldLabel("dx", 154, 0);
            offXBox = MakeFieldBox(174, 0);
            offXBox.Width = Theme.S(40);
            offYLabel = MakeFieldLabel("dy", 220, 0);
            offYBox = MakeFieldBox(240, 0);
            offYBox.Width = Theme.S(40);

            previewLabel = Theme.MakeLabel("Preview:");
            previewLabel.Font = Theme.Ui(8f);
            previewLabel.ForeColor = Theme.Muted;
            previewLabel.SetBounds(Theme.S(330), Theme.S(30), Theme.S(120), Theme.S(16));
            Controls.Add(previewLabel);
            previewBox = new PictureBox();
            previewBox.BorderStyle = BorderStyle.FixedSingle;
            previewBox.SizeMode = PictureBoxSizeMode.Zoom;
            previewBox.BackColor = Theme.Field;
            previewBox.SetBounds(Theme.S(330), Theme.S(48), Theme.S(120), Theme.S(120));
            Controls.Add(previewBox);

            waitLabel = MakeFieldLabel("Wait:", 12, 120);
            waitBox = MakeFieldBox(52, 118);
            rndBtn = Theme.MakeButton("+ random", false);
            rndBtn.SetBounds(Theme.S(122), Theme.S(119), Theme.S(74), Theme.S(22));
            rndBtn.Click += RndToggle;
            Controls.Add(rndBtn);
            rndMaxBox = MakeFieldBox(200, 118);

            msLabel = Theme.MakeLabel("ms (base + 0..max random)");
            msLabel.SetBounds(Theme.S(12), Theme.S(148), Theme.S(130), Theme.S(20));
            Controls.Add(msLabel);

            repeatLabel = Theme.MakeLabel("Repeat:");
            repeatLabel.SetBounds(Theme.S(150), Theme.S(148), Theme.S(40), Theme.S(20));
            Controls.Add(repeatLabel);
            repeatBox = MakeFieldBox(194, 146);
            repeatBox.Width = Theme.S(36);
            toLabel = Theme.MakeLabel("to");
            toLabel.SetBounds(Theme.S(234), Theme.S(148), Theme.S(14), Theme.S(20));
            Controls.Add(toLabel);
            repeatMaxBox = MakeFieldBox(252, 146);
            repeatMaxBox.Width = Theme.S(36);

            okBtn = Theme.MakeButton("OK", true);
            okBtn.SetBounds(Theme.S(170), Theme.S(182), Theme.S(64), Theme.S(26));
            okBtn.DialogResult = DialogResult.OK;
            okBtn.Click += OkClicked;
            Controls.Add(okBtn);

            cancelBtn = Theme.MakeButton("Cancel", false);
            cancelBtn.SetBounds(Theme.S(242), Theme.S(182), Theme.S(64), Theme.S(26));
            cancelBtn.DialogResult = DialogResult.Cancel;
            Controls.Add(cancelBtn);
            CancelButton = cancelBtn;
            AcceptButton = okBtn;

            Fill(s);
        }

        private Label MakeFieldLabel(string text, int x, int y)
        {
            Label l = Theme.MakeLabel(text);
            l.SetBounds(Theme.S(x), Theme.S(y), Theme.S(30), Theme.S(22));
            l.TextAlign = ContentAlignment.MiddleLeft;
            Controls.Add(l);
            return l;
        }

        private TextBox MakeFieldBox(int x, int y)
        {
            TextBox t = Theme.MakeTextBox();
            t.SetBounds(Theme.S(x), Theme.S(y), Theme.S(60), Theme.S(22));
            Controls.Add(t);
            return t;
        }

        private void Fill(Step s)
        {
            int idx = Array.IndexOf(StepUtil.EditorTypes, s.Type);
            typeCombo.SelectedIndex = idx >= 0 ? idx : 0;

            xBox.Text = s.X.ToString();
            yBox.Text = s.Y.ToString();
            x2Box.Text = s.X2.ToString();
            y2Box.Text = s.Y2.ToString();

            string baseDelay = s.Delay ?? "0";
            int extra = 0;
            int pos = baseDelay.IndexOf('-');
            if (pos > 0)
            {
                int lo, hi;
                if (int.TryParse(baseDelay.Substring(0, pos), out lo) && int.TryParse(baseDelay.Substring(pos + 1), out hi))
                    extra = hi - lo;
                baseDelay = baseDelay.Substring(0, pos);
            }
            waitBox.Text = baseDelay;
            rndMaxBox.Text = Math.Max(0, extra).ToString();
            rndOn = extra > 0;
            UpdateRndButton();

            bool isImage = s.Type == "findimg" || s.Type == "ifimg";
            if (isImage)
            {
                matchBox.Text = ImageStep.ThresholdOf(s.Key).ToString();
                string spec = (s.Hold ?? "").Trim().ToLowerInvariant();
                int comma = spec.IndexOf(',');
                if (spec == "tl")
                {
                    clickCombo.SelectedIndex = 1;
                }
                else if (comma > 0)
                {
                    clickCombo.SelectedIndex = 2;
                    offXBox.Text = spec.Substring(0, comma);
                    offYBox.Text = spec.Substring(comma + 1);
                }
                else
                {
                    clickCombo.SelectedIndex = 0;
                }

                Bitmap tpl;
                int thr;
                if (ImageStep.TryDecode(s.Key, out tpl, out thr))
                {
                    previewImage = tpl;
                    previewBox.Image = tpl;
                }
            }
            else
            {
                matchBox.Text = "90";
                clickCombo.SelectedIndex = 0;
                offXBox.Text = "0";
                offYBox.Text = "0";
            }
            UpdateOffsetEnabled();

            repeatBox.Text = Math.Max(1, s.Repeat).ToString();
            repeatMaxBox.Text = Math.Max(Math.Max(1, s.Repeat), s.RepeatMax).ToString();

            UpdateFields(typeCombo.SelectedItem == null ? "" : typeCombo.SelectedItem.ToString());
        }

        private void TypeChanged(object sender, EventArgs e)
        {
            UpdateFields(typeCombo.SelectedItem == null ? "" : typeCombo.SelectedItem.ToString());
        }

        private void UpdateFields(string typ)
        {
            bool showCoords = typ != "delay";
            bool showWait = typ != "click";
            bool showImage = typ == "findimg" || typ == "ifimg";

            SetVisible(showCoords, xLabel, xBox, yLabel, yBox, x2Label, x2Box, y2Label, y2Box);
            SetVisible(showWait, waitLabel, waitBox, rndBtn, rndMaxBox, msLabel);
            SetVisible(showImage, matchLabel, matchBox, matchPct, clickLabel, clickCombo, offXLabel, offXBox, offYLabel, offYBox, previewLabel, previewBox);

            Reflow(showCoords, showWait, showImage);
        }

        private void UpdateOffsetEnabled()
        {
            bool custom = clickCombo.SelectedIndex == 2;
            offXBox.Enabled = custom;
            offYBox.Enabled = custom;
        }

        private static void SetVisible(bool show, params Control[] controls)
        {
            foreach (Control c in controls)
                c.Visible = show;
        }

        /// <summary>
        /// Packs the visible rows together so a type that hides fields does not
        /// leave holes, and resizes the dialog to fit. Takes the intended
        /// visibility as arguments because Control.Visible is always false while
        /// the dialog has not been shown.
        /// </summary>
        private void Reflow(bool showCoords, bool showWait, bool showImage)
        {
            int dialogWidth = showImage ? Theme.S(470) : Theme.S(320);
            int y = Theme.S(62);
            if (showCoords)
            {
                PlaceRow(y, xLabel, xBox, yLabel, yBox);
                PlaceRow(y + Theme.S(28), x2Label, x2Box, y2Label, y2Box);
                y += Theme.S(56);
            }
            if (showImage)
            {
                matchLabel.SetBounds(Theme.S(12), y, Theme.S(44), Theme.S(22));
                matchBox.SetBounds(Theme.S(58), y, Theme.S(40), Theme.S(22));
                matchPct.SetBounds(Theme.S(102), y, Theme.S(20), Theme.S(22));
                int y2 = y + Theme.S(28);
                clickLabel.SetBounds(Theme.S(12), y2, Theme.S(44), Theme.S(22));
                clickCombo.SetBounds(Theme.S(58), y2, Theme.S(86), Theme.S(22));
                offXLabel.SetBounds(Theme.S(150), y2, Theme.S(16), Theme.S(22));
                offXBox.SetBounds(Theme.S(168), y2, Theme.S(36), Theme.S(22));
                offYLabel.SetBounds(Theme.S(210), y2, Theme.S(16), Theme.S(22));
                offYBox.SetBounds(Theme.S(228), y2, Theme.S(36), Theme.S(22));

                previewLabel.SetBounds(Theme.S(330), Theme.S(30), Theme.S(120), Theme.S(16));
                previewBox.SetBounds(Theme.S(330), Theme.S(48), Theme.S(120), Theme.S(120));
                y += Theme.S(56);
            }
            if (showWait)
            {
                PlaceRow(y, waitLabel, waitBox);
                rndBtn.Top = y;
                rndMaxBox.Top = y;
                msLabel.Top = y + Theme.S(30);
                y += Theme.S(52);
            }
            PlaceRow(y, repeatLabel, repeatBox);
            toLabel.Top = y;
            repeatMaxBox.Top = y;
            int by = y + Theme.S(36);
            okBtn.SetBounds(dialogWidth - Theme.S(150), by, Theme.S(64), Theme.S(26));
            cancelBtn.SetBounds(dialogWidth - Theme.S(78), by, Theme.S(64), Theme.S(26));
            ClientSize = new Size(dialogWidth, by + Theme.S(40));
        }

        private static void PlaceRow(int y, params Control[] controls)
        {
            foreach (Control c in controls)
            {
                c.Top = y;
                Label l = c as Label;
                if (l != null)
                {
                    l.Height = Theme.S(22);
                    l.TextAlign = ContentAlignment.MiddleLeft;
                }
            }
        }

        private void RndToggle(object sender, EventArgs e)
        {
            rndOn = !rndOn;
            UpdateRndButton();
        }

        private void UpdateRndButton()
        {
            rndBtn.Text = rndOn ? "+ random ON" : "+ random";
            rndMaxBox.Enabled = rndOn;
        }

        private void OkClicked(object sender, EventArgs e)
        {
            StepType = typeCombo.SelectedItem == null ? "click" : typeCombo.SelectedItem.ToString();
            XVal = ParseInt(xBox.Text);
            YVal = ParseInt(yBox.Text);
            X2Val = ParseInt(x2Box.Text);
            Y2Val = ParseInt(y2Box.Text);

            int baseDelay = ParseInt(waitBox.Text);
            if (baseDelay < 0) baseDelay = 0;
            if (rndOn)
            {
                int extra = ParseInt(rndMaxBox.Text);
                if (extra < 0) extra = 0;
                DelaySpec = baseDelay + "-" + (baseDelay + extra);
            }
            else
            {
                DelaySpec = baseDelay.ToString();
            }

            RepeatVal = ParseInt(repeatBox.Text);
            if (RepeatVal < 1) RepeatVal = 1;
            RepeatMaxVal = ParseInt(repeatMaxBox.Text);
            if (RepeatMaxVal < RepeatVal) RepeatMaxVal = RepeatVal;

            MatchVal = ParseInt(matchBox.Text);
            if (MatchVal < 0) MatchVal = 0;
            if (MatchVal > 100) MatchVal = 100;
            switch (clickCombo.SelectedIndex)
            {
                case 1:
                    OffsetSpec = "tl";
                    break;
                case 2:
                    OffsetSpec = ParseInt(offXBox.Text) + "," + ParseInt(offYBox.Text);
                    break;
                default:
                    OffsetSpec = "c";
                    break;
            }
        }

        private static int ParseInt(string s)
        {
            int n;
            return int.TryParse((s ?? "").Trim(), out n) ? n : 0;
        }

        /// <summary>F2: fill the position fields while the dialog is open.</summary>
        public void SetPosition(int x, int y)
        {
            xBox.Text = x.ToString();
            yBox.Text = y.ToString();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.DarkTitleBar(this);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (previewImage != null)
            {
                previewImage.Dispose();
                previewImage = null;
            }
            base.OnFormClosed(e);
        }
    }
}
