Imports System.Globalization
Imports MySql.Data.MySqlClient

Namespace Data

    ''' <summary>
    ''' Business, tax and receipt settings (table app_settings, one row per setting).
    ''' Tax is applied to NEW sales only; every sale keeps the rate it was sold with.
    ''' </summary>
    Public Module SettingsRepository

        Public Const BusinessName As String = "business_name"
        Public Const BusinessAddress As String = "business_address"
        Public Const BusinessTin As String = "business_tin"
        Public Const TaxLabel As String = "tax_label"
        Public Const TaxRatePercent As String = "tax_rate_percent"
        Public Const ReceiptFooter As String = "receipt_footer"

        Private Function Defaults() As Dictionary(Of String, String)
            Return New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase) From {
                {BusinessName, "Doughtown PH"},
                {BusinessAddress, ""},
                {BusinessTin, ""},
                {TaxLabel, "VAT"},
                {TaxRatePercent, "12.00"},
                {ReceiptFooter, "Thank you! Please come again."}
            }
        End Function

        ''' <summary>
        ''' Every setting. Missing rows (or a database not yet migrated) fall back to the defaults,
        ''' so screens and receipts never crash because of settings.
        ''' </summary>
        Public Function GetAll() As Dictionary(Of String, String)
            Dim values As Dictionary(Of String, String) = Defaults()
            Try
                Dim table As DataTable = FillTable("SELECT setting_key, setting_value FROM app_settings")
                For Each row As DataRow In table.Rows
                    values(Convert.ToString(row("setting_key"))) = Convert.ToString(row("setting_value"))
                Next
            Catch ex As MySqlException When IsSchemaError(ex)
                ' Not migrated yet: use defaults.
            End Try
            Return values
        End Function

        ''' <summary>The tax rate (percent) for a new sale. 0 when tax is off or the value is unreadable.</summary>
        Public Function GetTaxRate() As Decimal
            Return ParseRate(GetAll()(TaxRatePercent))
        End Function

        ''' <summary>Same, read inside the sale's own transaction so the rate saved equals the rate used.</summary>
        Friend Function GetTaxRate(conn As MySqlConnection, tx As MySqlTransaction) As Decimal
            Using cmd As New MySqlCommand("SELECT setting_value FROM app_settings WHERE setting_key = @key", conn, tx)
                cmd.Parameters.Add(Param("@key", MySqlDbType.VarChar, TaxRatePercent))
                Dim found As Object = cmd.ExecuteScalar()
                If found Is Nothing OrElse IsDBNull(found) Then Return 0D
                Return ParseRate(Convert.ToString(found))
            End Using
        End Function

        Public Function ParseRate(text As String) As Decimal
            Dim rate As Decimal
            If Not Decimal.TryParse(If(text, "").Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, rate) Then Return 0D
            If rate < 0D Then Return 0D
            If rate > 100D Then Return 100D
            Return Decimal.Round(rate, 2, MidpointRounding.AwayFromZero)
        End Function

        Public Function FormatRate(rate As Decimal) As String
            Return rate.ToString("0.00", CultureInfo.InvariantCulture)
        End Function

        ''' <summary>Saves the given settings in one transaction.</summary>
        Public Sub Save(values As IDictionary(Of String, String))
            Dim rate As Decimal = ParseRate(If(values.ContainsKey(TaxRatePercent), values(TaxRatePercent), "0"))
            Try
                ExecuteInTransaction(
                    Sub(conn, tx)
                        For Each pair As KeyValuePair(Of String, String) In values
                            Dim text As String = If(pair.Value, "").Trim()
                            If pair.Key = TaxRatePercent Then text = FormatRate(rate)
                            If text.Length > 255 Then
                                Throw New InvalidOperationException("Each setting must be 255 characters or fewer.")
                            End If
                            Using update As New MySqlCommand(
                                "UPDATE app_settings SET setting_value = @value WHERE setting_key = @key", conn, tx)
                                update.Parameters.Add(Param("@value", MySqlDbType.VarChar, text))
                                update.Parameters.Add(Param("@key", MySqlDbType.VarChar, pair.Key))
                                update.ExecuteNonQuery()
                            End Using
                            ' Does nothing when the row exists; creates it when it was missing.
                            Using insert As New MySqlCommand(
                                "INSERT IGNORE INTO app_settings (setting_key, setting_value) VALUES (@key, @value)", conn, tx)
                                insert.Parameters.Add(Param("@key", MySqlDbType.VarChar, pair.Key))
                                insert.Parameters.Add(Param("@value", MySqlDbType.VarChar, text))
                                insert.ExecuteNonQuery()
                            End Using
                        Next
                    End Sub)
            Catch ex As MySqlException When IsSchemaError(ex)
                Throw New InvalidOperationException(SchemaMigrationMessage, ex)
            End Try
        End Sub

    End Module

End Namespace
