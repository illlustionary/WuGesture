using System.Drawing;
using System.Windows.Forms;

namespace WuGesture.App;

/// <summary>
/// 简单的模态密码输入框，用于解锁导入/恢复配置中加密的 WebDAV 密码。
/// </summary>
internal sealed class PasswordPromptForm : Form
{
    private readonly TextBox passwordInput;
    private readonly Label errorLabel;

    public PasswordPromptForm(string title, string description, string? errorMessage = null)
    {
        Text = title;
        ShowIcon = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Padding = new Padding(16)
        };

        var descriptionLabel = new Label
        {
            Text = description,
            AutoSize = true,
            MaximumSize = new Size(360, 0)
        };

        errorLabel = new Label
        {
            Text = errorMessage ?? "",
            AutoSize = true,
            Visible = !string.IsNullOrEmpty(errorMessage),
            ForeColor = Color.Firebrick
        };

        passwordInput = new TextBox
        {
            UseSystemPasswordChar = true,
            Width = 360
        };

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Dock = DockStyle.Fill
        };
        var confirmButton = new Button
        {
            Text = "确定",
            AutoSize = true,
            DialogResult = DialogResult.OK,
            Enabled = false
        };
        var cancelButton = new Button
        {
            Text = "取消",
            AutoSize = true,
            DialogResult = DialogResult.Cancel
        };
        passwordInput.TextChanged += (_, _) => confirmButton.Enabled = passwordInput.Text.Length > 0;

        buttons.Controls.Add(confirmButton);
        buttons.Controls.Add(cancelButton);
        AcceptButton = confirmButton;
        CancelButton = cancelButton;

        layout.Controls.Add(descriptionLabel);
        layout.Controls.Add(errorLabel);
        layout.Controls.Add(passwordInput);
        layout.Controls.Add(buttons);
        Controls.Add(layout);
        Shown += (_, _) => passwordInput.Focus();
    }

    public string Password => passwordInput.Text;
}
