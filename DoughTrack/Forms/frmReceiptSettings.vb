Imports DoughTrack.Data
Imports DoughTrack.Helpers

''' <summary>
''' Admin dialog for the business details printed on receipts and for the tax rate.
''' Tax is added on top of item prices. A new rate applies to NEW sales only:
''' every past sale keeps the rate it was made with. Set the rate to 0 to turn tax off.
''' </summary>
Public Class frmReceiptSettings
    Inherits Form

    Private ReadOnly _businessName As TextBox
    Private ReadOnly _address As TextBox
    Private ReadOnly _tin As TextBox
    Private ReadOnly _taxLabel As TextBox
    Private ReadOnly _taxRate As NumericUpDown
    Private ReadOnly _footer As TextBox
    Private ReadOnly _message As Label

    Public Sub New()
        Font = New Font("Segoe UI", 10.0!)
        Text = "Receipt and Tax Settings"
        StartPosition = FormStartPosition.CenterParent
        FormBorderStyle = FormBorderStyle.FixedDialog
        MaximizeBox = False
        MinimizeBox = False
        ClientSize = New Size(560, 460)
        BackColor = UiTheme.Content

        Dim layout As New TableLayoutPanel With {
            .Dock = DockStyle.Fill,
            .Padding = New Padding(18),
            .ColumnCount = 2,
            .RowCount = 8
        }
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Absolute, 150))
        layout.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 100))
        For i As Integer = 0 To 5
            layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 42))
        Next
        layout.RowStyles.Add(New RowStyle(SizeType.Absolute, 70))
        layout.RowStyles.Add(New RowStyle(SizeType.Percent, 100))

        _businessName = New TextBox With {.Dock = DockStyle.Fill, .MaxLength = 100}
        _address = New TextBox With {.Dock = DockStyle.Fill, .MaxLength = 200}
        _tin = New TextBox With {.Dock = DockStyle.Fill, .MaxLength = 50}
        _taxLabel = New TextBox With {.Dock = DockStyle.Left, .Width = 120, .MaxLength = 20}
        _taxRate = New NumericUpDown With {
            .DecimalPlaces = 2,
            .Minimum = 0D,
            .Maximum = 100D,
            .Dock = DockStyle.Left,
            .Width = 120
        }
        _footer = New TextBox With {.Dock = DockStyle.Fill, .MaxLength = 200}

        layout.Controls.Add(FieldLabel("Business name"), 0, 0)
        layout.Controls.Add(_businessName, 1, 0)
        layout.Controls.Add(FieldLabel("Address"), 0, 1)
        layout.Controls.Add(_address, 1, 1)
        layout.Controls.Add(FieldLabel("TIN (optional)"), 0, 2)
        layout.Controls.Add(_tin, 1, 2)
        layout.Controls.Add(FieldLabel("Tax name"), 0, 3)
        layout.Controls.Add(_taxLabel, 1, 3)
        layout.Controls.Add(FieldLabel("Tax rate (%)"), 0, 4)
        layout.Controls.Add(_taxRate, 1, 4)
        layout.Controls.Add(FieldLabel("Receipt footer"), 0, 5)
        layout.Controls.Add(_footer, 1, 5)

        Dim hint As New Label With {
            .Text = "Tax is added on top of the item prices (for example 12% VAT). " &
                    "A new rate applies to new sales only; past sales keep the rate they were made with. " &
                    "Enter 0 to turn tax off.",
            .Dock = DockStyle.Fill,
            .ForeColor = UiTheme.TextMuted
        }
        layout.Controls.Add(hint, 0, 6)
        layout.SetColumnSpan(hint, 2)

        _message = New Label With {.Dock = DockStyle.Top, .Height = 28, .ForeColor = UiTheme.Danger}
        Dim buttons As New FlowLayoutPanel With {
            .Dock = DockStyle.Bottom,
            .Height = 50,
            .FlowDirection = FlowDirection.RightToLeft,
            .Padding = New Padding(0, 6, 18, 0)
        }
        Dim saveButton As Button = UiTheme.MakeButton("Save")
        Dim cancelButton As Button = UiTheme.MakeButton("Cancel")
        buttons.Controls.Add(saveButton)
        buttons.Controls.Add(cancelButton)

        layout.Controls.Add(_message, 0, 7)
        layout.SetColumnSpan(_message, 2)
        Controls.Add(layout)
        Controls.Add(buttons)

        AcceptButton = saveButton
        CancelButton = cancelButton
        AddHandler saveButton.Click, AddressOf SaveSettings
        AddHandler cancelButton.Click, Sub() Close()

        LoadValues()
    End Sub

    Private Sub LoadValues()
        Try
            Dim values As Dictionary(Of String, String) = SettingsRepository.GetAll()
            _businessName.Text = values(SettingsRepository.BusinessName)
            _address.Text = values(SettingsRepository.BusinessAddress)
            _tin.Text = values(SettingsRepository.BusinessTin)
            _taxLabel.Text = values(SettingsRepository.TaxLabel)
            _taxRate.Value = SettingsRepository.ParseRate(values(SettingsRepository.TaxRatePercent))
            _footer.Text = values(SettingsRepository.ReceiptFooter)
        Catch ex As Exception
            Debug.WriteLine("RECEIPT SETTINGS LOAD ERROR: " & ex.ToString())
            _message.Text = "Unable to read the settings. Check the database connection."
        End Try
    End Sub

    Private Sub SaveSettings(sender As Object, e As EventArgs)
        _message.Text = ""
        If _businessName.Text.Trim() = "" Then
            _message.Text = "Enter the business name."
            Return
        End If

        Dim values As New Dictionary(Of String, String) From {
            {SettingsRepository.BusinessName, _businessName.Text.Trim()},
            {SettingsRepository.BusinessAddress, _address.Text.Trim()},
            {SettingsRepository.BusinessTin, _tin.Text.Trim()},
            {SettingsRepository.TaxLabel, If(_taxLabel.Text.Trim() = "", "Tax", _taxLabel.Text.Trim())},
            {SettingsRepository.TaxRatePercent, SettingsRepository.FormatRate(_taxRate.Value)},
            {SettingsRepository.ReceiptFooter, _footer.Text.Trim()}
        }
        Try
            SettingsRepository.Save(values)
            DialogResult = DialogResult.OK
            Close()
        Catch ex As InvalidOperationException
            _message.Text = ex.Message
        Catch ex As Exception
            Debug.WriteLine("RECEIPT SETTINGS SAVE ERROR: " & ex.ToString())
            _message.Text = "Unable to save the settings. Check the database connection."
        End Try
    End Sub

    Private Shared Function FieldLabel(caption As String) As Label
        Return New Label With {.Text = caption, .Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleLeft}
    End Function

End Class
