using System;
using System.Drawing;
using System.Windows.Forms;
using NLog;
using NLog.Targets;

namespace DataSender
{
    /// <summary>
    /// Custom NLog target that writes log messages to a RichTextBox with color coding.
    /// </summary>
    [Target("RichTextBox")]
    public sealed class RichTextBoxTarget : TargetWithLayout
    {
        private RichTextBox _richTextBox;

        public void SetRichTextBox(RichTextBox rtb)
        {
            _richTextBox = rtb;
        }

        protected override void Write(LogEventInfo logEvent)
        {
            var message = Layout.Render(logEvent);
            var rtb = _richTextBox;

            if (rtb == null || rtb.IsDisposed) return;

            if (rtb.InvokeRequired)
                rtb.BeginInvoke(new Action(() => AppendLog(rtb, message, logEvent.Level)));
            else
                AppendLog(rtb, message, logEvent.Level);
        }

        private void AppendLog(RichTextBox rtb, string message, LogLevel level)
        {
            if (rtb.IsDisposed) return;

            Color color;
            if (level == LogLevel.Error) color = Color.FromArgb(255, 100, 100);
            else if (level == LogLevel.Warn) color = Color.FromArgb(255, 200, 100);
            else if (level == LogLevel.Info) color = Color.FromArgb(100, 220, 130);
            else color = Color.FromArgb(160, 160, 160);

            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionLength = 0;
            rtb.SelectionColor = color;
            rtb.AppendText(message + Environment.NewLine);
            rtb.ScrollToCaret();

            // Keep log manageable
            if (rtb.Lines.Length > 5000)
            {
                int removeUpTo = rtb.GetFirstCharIndexFromLine(1000);
                rtb.Select(0, removeUpTo);
                rtb.SelectedText = "";
            }
        }
    }
}
