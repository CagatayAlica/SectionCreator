using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SectionCreator
{
    public partial class FsaProgressForm : Form
    {
        private readonly CancellationTokenSource _cancellation = new CancellationTokenSource();

        public FsaProgressForm()
        {
            InitializeComponent();
            Cancel.Click += Cancel_Click;
        }

        public CancellationToken CancellationToken => _cancellation.Token;

        private void Cancel_Click(object sender, System.EventArgs e)
        {
            _cancellation.Cancel();
            Cancel.Enabled = false;
            SetStatus("Cancelling FSA...");
        }

        protected override void OnShown(System.EventArgs e)
        {
            base.OnShown(e);

            var activeForm = Owner ?? Form.ActiveForm;
            if (activeForm == null || activeForm.IsDisposed)
                return;

            StartPosition = FormStartPosition.Manual;
            Location = new Point(
                activeForm.Left + (activeForm.Width - Width) / 2,
                activeForm.Top + (activeForm.Height - Height) / 2);
        }

        public void SetStatus(string status)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            statusLabel.Text = status;
            statusLabel.Refresh();
        }
    }
}
