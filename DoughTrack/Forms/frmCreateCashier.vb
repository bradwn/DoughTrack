Imports DoughTrack.Data
Imports DoughTrack.Helpers

Public Class frmCreateCashier
    Inherits Form

    Private ReadOnly _username As TextBox
    Private ReadOnly _fullName As TextBox
    Private ReadOnly _password As TextBox
    Private ReadOnly _message As Label

    Public Sub New()
        Text = "Create Cashier Account"
        StartPosition = FormStartPosition.CenterParent
        FormBorderStyle = FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ClientSize = New Size(500, 300)
        BackColor = UiTheme.Content

        Dim layout As New TableLayoutPanel With {.Dock = DockStyle.Fill, .Padding = New Padding(18), .ColumnCount = 2, .RowCount = 5}
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 145))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        For i As Integer = 0 To 3
            layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 44))
        Next
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))
        _username = New TextBox With {.Dock = DockStyle.Fill, .MaxLength = 50}
        _fullName = New TextBox With {.Dock = DockStyle.Fill, .MaxLength = 100}
        _password = New TextBox With {.Dock = DockStyle.Fill, .MaxLength = 100, .UseSystemPasswordChar = True}
        _message = New Label With {.Dock = DockStyle.Fill, .ForeColor = UiTheme.Danger}
        layout.Controls.Add(FieldLabel("Username"), 0, 0)
        layout.Controls.Add(_username, 1, 0)
        layout.Controls.Add(FieldLabel("Full name"), 0, 1)
        layout.Controls.Add(_fullName, 1, 1)
        layout.Controls.Add(FieldLabel("Temporary password"), 0, 2)
        layout.Controls.Add(_password, 1, 2)
        layout.Controls.Add(_message, 0, 3)
        layout.SetColumnSpan(_message, 2)
        Dim actions As New FlowLayoutPanel With {.Dock = DockStyle.Fill, .FlowDirection = FlowDirection.RightToLeft}
        Dim create As Button = UiTheme.MakeButton("Create Cashier")
        Dim cancel As Button = UiTheme.MakeButton("Cancel")
        actions.Controls.Add(create)
        actions.Controls.Add(cancel)
        layout.Controls.Add(actions, 0, 4)
        layout.SetColumnSpan(actions, 2)
        Controls.Add(layout)
        AddHandler create.Click, AddressOf CreateAccount
        AddHandler cancel.Click, Sub() Close()
    End Sub

    Private Sub CreateAccount(sender As Object, e As EventArgs)
        Dim username = _username.Text.Trim()
        Dim fullName = _fullName.Text.Trim()
        If username.Length < 3 OrElse username.Contains(" ") OrElse fullName = "" OrElse _password.Text.Length < 8 Then
            _message.Text = "Enter a valid username, full name, and password of at least 8 characters."
            Return
        End If
        Try
            UserRepository.CreateUser(username, PasswordHelper.HashPassword(_password.Text), fullName, "Cashier")
            DialogResult = DialogResult.OK
            Close()
        Catch ex As Exception
            Debug.WriteLine("CREATE CASHIER ERROR: " & ex.ToString())
            _message.Text = If(TypeOf ex Is MySql.Data.MySqlClient.MySqlException AndAlso DirectCast(ex, MySql.Data.MySqlClient.MySqlException).Number = 1062,
                               "That username is already in use.", "Unable to create the Cashier account. Check the database and migration.")
        End Try
    End Sub

    Private Shared Function FieldLabel(caption As String) As Label
        Return New Label With {.Text = caption, .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft}
    End Function
End Class
