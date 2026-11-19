Imports DoughTrack.Data
Imports DoughTrack.Helpers
Imports DoughTrack.Models

Public Class frmLogin
    Private ReadOnly _employeeLoginButton As Button

    Public Sub New()
        InitializeComponent()
        _employeeLoginButton = New Button With {
            .Text = "Employee Login",
            .Font = New Font("Segoe UI", 12.5F, FontStyle.Bold),
            .Size = New Size(220, 40),
            .FlatStyle = FlatStyle.Flat,
            .BackColor = Color.White,
            .ForeColor = Color.Black,
            .Cursor = Cursors.Hand,
            .Enabled = False,
            .Margin = New Padding(0, 0, 0, 12),
            .UseVisualStyleBackColor = False
        }
        _employeeLoginButton.FlatAppearance.BorderColor = UiTheme.Line
        pnlForm.Controls.Add(_employeeLoginButton)
        pnlForm.Controls.SetChildIndex(_employeeLoginButton, pnlForm.Controls.IndexOf(pnlLinks))
        AddHandler _employeeLoginButton.Click, AddressOf EmployeeLogin_Click
        UiTheme.EnableResponsiveScaling(Me, 900.0F, 600.0F)
        AddHandler Me.Resize, AddressOf AdjustLoginLayout
        AddHandler Me.Shown, AddressOf AdjustLoginLayout
    End Sub

    Private Sub AdjustLoginLayout(sender As Object, e As EventArgs)
        If split Is Nothing OrElse split.IsDisposed Then Return
        Dim s As Single = UiTheme.ComputeWindowScale(Me.ClientSize, 900.0F, 600.0F)
        Dim fieldW As Integer = Math.Max(320, Math.Min(480, CInt(Math.Round(340 * s))))
        Dim fieldH As Integer = Math.Max(42, CInt(Math.Round(42 * s)))
        pnlUser.Size = New Size(fieldW, fieldH)
        pnlPass.Size = New Size(fieldW, fieldH)
        lblMessage.Size = New Size(fieldW, Math.Max(28, CInt(Math.Round(26 * s))))
        pnlLinks.Size = New Size(fieldW, Math.Max(30, CInt(Math.Round(30 * s))))
        btnLogin.Size = New Size(Math.Max(120, CInt(Math.Round(124 * s))), Math.Max(42, CInt(Math.Round(42 * s))))
        _employeeLoginButton.Size = New Size(Math.Min(fieldW, Math.Max(190, CInt(Math.Round(220 * s)))),
                                             Math.Max(40, CInt(Math.Round(40 * s))))
        picLogo.Size = New Size(Math.Max(320, CInt(Math.Round(380 * s))), Math.Max(210, CInt(Math.Round(250 * s))))
        lblLogoFallback.Size = picLogo.Size
        lblTagline.Size = New Size(picLogo.Width, Math.Max(40, CInt(Math.Round(40 * s))))
    End Sub

    Private Sub frmLogin_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Dim logo As Image = UiTheme.LogoImage()
        If logo Is Nothing Then
            picLogo.Visible = False
            lblLogoFallback.Visible = True
            Return
        End If
        picLogo.Image = logo
        picLogo.Visible = True
        lblLogoFallback.Visible = False
    End Sub

    ' Runs once, right after the login window appears.
    Private Sub frmLogin_Shown(sender As Object, e As EventArgs) Handles Me.Shown
        CheckFirstRun()
    End Sub

    ''' <summary>
    ''' If the users table is empty (new installation), ask the installer to create the Admin account.
    ''' If it already has users, nothing happens.
    ''' </summary>
    Private Sub CheckFirstRun()
        Try
            If UserRepository.CountUsers() > 0 Then
                _employeeLoginButton.Enabled = True
                Return
            End If
        Catch ex As Exception
            _employeeLoginButton.Enabled = False
            lblMessage.ForeColor = Color.Firebrick
            lblMessage.Text = "Unable to reach the database. Check that MySQL is running and appsettings.json is correct."
            Debug.WriteLine("FIRST-RUN CHECK ERROR: " & ex.ToString())
            Return
        End Try

        btnLogin.Enabled = False
        _employeeLoginButton.Enabled = False
        Using setup As New frmFirstRunSetup()
            If setup.ShowDialog(Me) = DialogResult.OK Then
                btnLogin.Enabled = True
                _employeeLoginButton.Enabled = True
                txtUsername.Text = setup.CreatedUsername
                lblMessage.ForeColor = Color.SeaGreen
                lblMessage.Text = "Admin account created. Please log in."
                txtPassword.Focus()
            Else
                lblMessage.ForeColor = Color.Firebrick
                lblMessage.Text = "No Admin account exists yet. Close DoughTrack and open it again to create one."
            End If
        End Using
    End Sub

    Private Sub btnLogin_Click(sender As Object, e As EventArgs) Handles btnLogin.Click
        lblMessage.ForeColor = Color.Firebrick
        lblMessage.Text = ""

        Dim username As String = txtUsername.Text.Trim()
        Dim password As String = txtPassword.Text

        ' 1. Validate blank fields
        If username = "" OrElse password = "" Then
            lblMessage.Text = "Please enter your username and password."
            Return
        End If

        Try
            ' 2. Look up the user and check the password
            Dim foundUser = UserRepository.GetByUsername(username)

            If foundUser Is Nothing OrElse
               Not PasswordHelper.VerifyPassword(password, foundUser.PasswordHash) Then
                ' Same message for both cases, so nobody can guess which usernames exist.
                lblMessage.Text = "Incorrect username or password."
                txtPassword.Clear()
                txtPassword.Focus()
                Return
            End If

            ' 3. Success: switch the main window directly to frmMain and close the login form.
            Session.CurrentUser = foundUser
            Session.IsEmployeeMode = False
            My.Application.SwitchToMain()

        Catch ex As Exception
            ' Friendly message for the user...
            lblMessage.Text = "Unable to log in. Please check the database connection."
            ' ...technical details for you, shown in Visual Studio's Output window.
            Debug.WriteLine("LOGIN ERROR: " & ex.ToString())
        End Try
    End Sub

    Private Sub EmployeeLogin_Click(sender As Object, e As EventArgs)
        Session.CurrentUser = New User With {
            .Username = "employee",
            .FullName = "Employee"
        }
        Session.IsEmployeeMode = True
        My.Application.SwitchToMain()
    End Sub

    Private Sub btnExit_Click(sender As Object, e As EventArgs) Handles btnExit.Click
        Application.Exit()
    End Sub

End Class
