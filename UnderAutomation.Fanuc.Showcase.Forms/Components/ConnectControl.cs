using UnderAutomation.Fanuc;
using UnderAutomation.Fanuc.Common;
using UnderAutomation.Fanuc.License;

public partial class ConnectControl : UserControl, IUserControl
{
    FanucRobot _robot;

    private static ConnectControl Instance;


    public ConnectControl(FanucRobot Fanuc)
    {
        Instance = this;

        _robot = Fanuc;
        InitializeComponent();

        var parameters = Config.Current.ConnectParameters ?? new ConnectionParameters();

        // Use stored information or set to default
        txtIP.Text = parameters.Address ?? "192.168.0.1";

        chkTelnet.Checked = parameters.Telnet.Enable;
        txtTelnetKclPassword.Text = parameters.Telnet.TelnetKclPassword;

        chkFtp.Checked = parameters.Ftp.Enable;
        chkSftp.Checked = parameters.Ftp.UseSftp;
        txtFtpUser.Text = parameters.Ftp.FtpUser;
        txtFtpPassword.Text = parameters.Ftp.FtpPassword;
        txtSftpHostKeyFingerprint.Text = parameters.Ftp.SftpHostKeyFingerprint;
        txtSftpHostKeyFingerprint.Enabled = chkSftp.Checked;

        chkSnpx.Checked = parameters.Snpx.Enable;

        chkRmi.Checked = parameters.Rmi.Enable;

        chkStreamMotion.Checked = parameters.StreamMotion.Enable;
        cbStreamMotionVersion.Text = parameters.StreamMotion.ProtocolVersion.ToString();

        chkCgtp.Checked = parameters.Cgtp.Enable;
        txtCgtpLogin.Text = parameters.Cgtp.Login;
        txtCgtpPassword.Text = parameters.Cgtp.Password;

        foreach (Languages language in Enum.GetValues<Languages>())
        {
            cbLanguage.Items.Add(language.ToString());
        }
        cbLanguage.SelectedItem = parameters.Language.ToString();
    }

    public static Languages GetSelectedLanguage()
    {
        return Enum.Parse<Languages>(Instance.cbLanguage.SelectedItem.ToString());
    }

    #region IUserControl
    public bool FeatureEnabled => _robot.Enabled;

    public string Title => "Connection";

    public void OnClose() { }

    public void OnOpen() { ValidateLicense(); }

    public void PeriodicUpdate()
    {
        var connected = FeatureEnabled;
        btnDisconnect.Enabled = connected;
        btnConnect.Text = connected ? "Reconnect" : "Connect";
        lblConnected.Text = connected ? "Connected" : "Disconnected";
        lblConnected.ForeColor = connected ? Color.Green : Color.Red;

        // Only an SFTP connection has a host key: the field stays empty with FTP
        var hostKey = _robot.Ftp.Connected && _robot.Ftp.IsSftp ? _robot.Ftp.HostKeyFingerprint ?? "" : "";
        if (txtHostKeyFingerprint.Text != hostKey) txtHostKeyFingerprint.Text = hostKey;
        btnCopyHostKey.Enabled = hostKey != "";
        btnUseHostKey.Enabled = hostKey != "" && hostKey != txtSftpHostKeyFingerprint.Text.Trim();
    }
    #endregion

    public void ValidateLicense()
    {
        var licenseInfo = FanucRobot.LicenseInfo;
        var isActiveLicense = licenseInfo.State == LicenseState.Licensed || licenseInfo.State == LicenseState.Trial || licenseInfo.State == LicenseState.ExtraTrial;

        lblLicense.Text = "License state : " + FanucRobot.LicenseInfo.State;
        lblLicense.ForeColor = isActiveLicense ? Color.Green : Color.Black;
    }

    private void btnConnect_Click(object sender, EventArgs e)
    {
        if (e is KeyEventArgs && ((KeyEventArgs)e).KeyCode != Keys.Enter) return;
        var parameters = new ConnectionParameters();
        parameters.Address = txtIP.Text;
        parameters.Language = GetSelectedLanguage();

        parameters.Telnet.Enable = chkTelnet.Checked;
        parameters.Telnet.TelnetKclPassword = txtTelnetKclPassword.Text;

        parameters.Ftp.Enable = chkFtp.Checked;
        parameters.Ftp.FtpUser = txtFtpUser.Text;
        parameters.Ftp.FtpPassword = txtFtpPassword.Text;

        // robot.Ftp is the same client for FTP and SFTP: only this flag changes.
        // With SFTP, the user and the password are a user account of the controller.
        parameters.Ftp.UseSftp = chkSftp.Checked;

        // Optional. Without a fingerprint, any host key is accepted.
        var expectedHostKey = txtSftpHostKeyFingerprint.Text.Trim();
        parameters.Ftp.SftpHostKeyFingerprint = expectedHostKey == "" ? null : expectedHostKey;

        parameters.Snpx.Enable = chkSnpx.Checked;

        parameters.Rmi.Enable = chkRmi.Checked;

        parameters.StreamMotion.Enable = chkStreamMotion.Checked;
        parameters.StreamMotion.ProtocolVersion = int.Parse(cbStreamMotionVersion.Text);

        parameters.Cgtp.Enable = chkCgtp.Checked;
        parameters.Cgtp.Login = txtCgtpLogin.Text;
        parameters.Cgtp.Password = txtCgtpPassword.Text;


        // Store information
        Config.Current.ConnectParameters = parameters;
        Config.Save();

        if (parameters.Address == "127.0.0.1" || string.Equals(parameters.Address, "localhost", StringComparison.InvariantCultureIgnoreCase) || string.Equals(parameters.Address, "loopback", StringComparison.InvariantCultureIgnoreCase))
        {
            if (MessageBox.Show("Please enter the path to your ROBOGUIDE folder instead of the localhost IP so that the SDK can read the services.txt and connect to the correct TCP ports. Go on anyway?", "Make sure you use localhost ?", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        }

        try
        {
            // Connect to the robot
            _robot.Connect(parameters);
        }
        catch (InvalidLicenseException)
        {
            MessageBox.Show("Your licence is invalid. Please obtain a Trial Licence or enter the licence key you receive after purchasing the SDK", "License error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            MainForm.Instance.SelectNode<LicenseControl>();
        }
    }

    private void btnDisconnect_Click(object sender, EventArgs e)
    {
        // Disconnect all services
        _robot.Disconnect();
    }

    private void chkSftp_CheckedChanged(object sender, EventArgs e)
    {
        // The expected host key only applies to SFTP
        txtSftpHostKeyFingerprint.Enabled = chkSftp.Checked;
    }

    private void btnCopyHostKey_Click(object sender, EventArgs e)
    {
        if (txtHostKeyFingerprint.Text != "") Clipboard.SetText(txtHostKeyFingerprint.Text);
    }

    // Pin the host key of the connected controller: the next connections are refused if the controller presents another key
    private void btnUseHostKey_Click(object sender, EventArgs e)
    {
        if (txtHostKeyFingerprint.Text == "") return;

        txtSftpHostKeyFingerprint.Text = txtHostKeyFingerprint.Text;

        // Store it now, so that it is not lost if the application is closed before the next connection
        if (Config.Current.ConnectParameters != null)
        {
            Config.Current.ConnectParameters.Ftp.SftpHostKeyFingerprint = txtHostKeyFingerprint.Text;
            Config.Save();
        }
    }

    private void lnkConfigureTelnet_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
    {
        MainForm.Instance.OpenUrl("https://underautomation.com/fanuc/documentation/enable-telnet");
    }
}
