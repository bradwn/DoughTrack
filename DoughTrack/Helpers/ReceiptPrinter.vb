Imports System.Drawing.Printing
Imports DoughTrack.Data
Imports DoughTrack.Models

Namespace Helpers

    ''' <summary>One printed line of a receipt.</summary>
    Friend Class ReceiptRow
        Public Enum RowKind
            Centered
            LeftRight
            Rule
        End Enum

        Public Property Kind As RowKind
        Public Property Left As String = ""
        Public Property Right As String = ""
        Public Property Bold As Boolean
    End Class

    ''' <summary>Draws the receipt rows page by page for a PrintDocument.</summary>
    Friend NotInheritable Class ReceiptJob
        Private ReadOnly _rows As List(Of ReceiptRow)
        Private _index As Integer

        Public Sub New(rows As List(Of ReceiptRow))
            _rows = rows
        End Sub

        Public Sub BeginPrint(sender As Object, e As PrintEventArgs)
            _index = 0
        End Sub

        Public Sub PrintPage(sender As Object, e As PrintPageEventArgs)
            Dim g As Graphics = e.Graphics
            Dim bounds As Rectangle = e.MarginBounds
            Dim y As Single = bounds.Top
            e.HasMorePages = False

            Using normal As New Font("Segoe UI", 8.5F),
                  bold As New Font("Segoe UI", 8.5F, FontStyle.Bold),
                  rulePen As New Pen(Color.Black) With {.DashStyle = Drawing2D.DashStyle.Dash},
                  centerFormat As New StringFormat With {
                      .Alignment = StringAlignment.Center,
                      .Trimming = StringTrimming.EllipsisCharacter,
                      .FormatFlags = StringFormatFlags.NoWrap},
                  leftFormat As New StringFormat With {
                      .Alignment = StringAlignment.Near,
                      .Trimming = StringTrimming.EllipsisCharacter,
                      .FormatFlags = StringFormatFlags.NoWrap},
                  rightFormat As New StringFormat With {
                      .Alignment = StringAlignment.Far,
                      .FormatFlags = StringFormatFlags.NoWrap}

                While _index < _rows.Count
                    Dim row As ReceiptRow = _rows(_index)
                    Dim font As Font = If(row.Bold, bold, normal)
                    Dim height As Single = font.GetHeight(g) + 3.0F

                    If y + height > bounds.Bottom AndAlso y > bounds.Top Then
                        e.HasMorePages = True
                        Exit While
                    End If

                    Select Case row.Kind
                        Case ReceiptRow.RowKind.Centered
                            g.DrawString(row.Left, font, Brushes.Black,
                                         New RectangleF(bounds.Left, y, bounds.Width, height), centerFormat)
                        Case ReceiptRow.RowKind.LeftRight
                            Dim rightWidth As Single = 0.0F
                            If row.Right <> "" Then
                                rightWidth = g.MeasureString(row.Right, font).Width
                                g.DrawString(row.Right, font, Brushes.Black,
                                             New RectangleF(bounds.Left, y, bounds.Width, height), rightFormat)
                            End If
                            Dim leftWidth As Single = Math.Max(10.0F, bounds.Width - rightWidth - 6.0F)
                            g.DrawString(row.Left, font, Brushes.Black,
                                         New RectangleF(bounds.Left, y, leftWidth, height), leftFormat)
                        Case Else
                            g.DrawLine(rulePen, bounds.Left, y + height / 2.0F, bounds.Right, y + height / 2.0F)
                    End Select

                    y += height
                    _index += 1
                End While
            End Using
        End Sub
    End Class

    ''' <summary>
    ''' Builds and shows the receipt for a saved sale. The receipt reads everything from the saved sale
    ''' (names, prices, the tax rate the sale was made with) plus the business details from Settings.
    ''' </summary>
    Public Module ReceiptPrinter

        ''' <summary>Receipt number shown on screen and on paper, for example DT-000123.</summary>
        Public Function ReceiptNumber(saleId As Integer) As String
            Return "DT-" & saleId.ToString("000000")
        End Function

        ''' <summary>Opens a print preview of the receipt. The Print button inside it sends it to a printer.</summary>
        Public Sub ShowPreview(owner As IWin32Window, saleId As Integer)
            Dim sale As Sale
            Dim info As Dictionary(Of String, String)
            Try
                sale = SaleRepository.GetSale(saleId)
                info = SettingsRepository.GetAll()
            Catch ex As Exception
                Debug.WriteLine("RECEIPT READ ERROR: " & ex.ToString())
                MessageBox.Show(owner, "The receipt could not be prepared. Please check the database connection.",
                                "Receipt", MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End Try

            If sale Is Nothing Then
                MessageBox.Show(owner, "That sale is not in the database.", "Receipt",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning)
                Return
            End If

            Try
                Dim job As New ReceiptJob(BuildRows(sale, info))
                Using doc As New PrintDocument()
                    doc.DocumentName = "Receipt " & ReceiptNumber(saleId)
                    doc.DefaultPageSettings.PaperSize = New PaperSize("Receipt 80mm", 315, 1100)
                    doc.DefaultPageSettings.Margins = New Margins(12, 12, 12, 12)
                    AddHandler doc.BeginPrint, AddressOf job.BeginPrint
                    AddHandler doc.PrintPage, AddressOf job.PrintPage
                    Using preview As New PrintPreviewDialog()
                        preview.Document = doc
                        preview.Text = "Receipt " & ReceiptNumber(saleId)
                        preview.StartPosition = FormStartPosition.CenterParent
                        preview.ClientSize = New Size(520, 760)
                        preview.ShowDialog(owner)
                    End Using
                End Using
            Catch ex As Exception
                Debug.WriteLine("RECEIPT PRINT ERROR: " & ex.ToString())
                MessageBox.Show(owner,
                                "The receipt could not be shown. Windows needs at least one printer installed " &
                                "(for example ""Microsoft Print to PDF"").",
                                "Receipt", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            End Try
        End Sub

        Private Function BuildRows(sale As Sale, info As Dictionary(Of String, String)) As List(Of ReceiptRow)
            Dim rows As New List(Of ReceiptRow)

            rows.Add(Centered(info(SettingsRepository.BusinessName), True))
            If info(SettingsRepository.BusinessAddress).Trim() <> "" Then
                rows.Add(Centered(info(SettingsRepository.BusinessAddress), False))
            End If
            If info(SettingsRepository.BusinessTin).Trim() <> "" Then
                rows.Add(Centered("TIN: " & info(SettingsRepository.BusinessTin), False))
            End If
            rows.Add(Rule())

            rows.Add(Pair("Receipt No.", ReceiptNumber(sale.SaleId), False))
            rows.Add(Pair("Date", sale.SaleDateTime.ToString("MMM d, yyyy h:mm tt"), False))
            If sale.CashierName.Trim() <> "" Then rows.Add(Pair("Cashier", sale.CashierName, False))
            rows.Add(Rule())

            For Each line As SaleItem In sale.Lines
                Dim name As String = If(line.MenuItemName, "").Trim()
                If name = "" Then name = "Item " & line.MenuItemId.ToString()
                rows.Add(Pair(name, "", False))
                rows.Add(Pair("   " & line.Quantity.ToString() & " x " & UiTheme.FormatMoney(line.UnitPrice),
                              UiTheme.FormatMoney(line.Quantity * line.UnitPrice), False))
            Next
            rows.Add(Rule())

            rows.Add(Pair("Subtotal", UiTheme.FormatMoney(sale.Subtotal), False))
            If sale.TaxRate > 0D Then
                Dim label As String = info(SettingsRepository.TaxLabel).Trim()
                If label = "" Then label = "Tax"
                rows.Add(Pair(label & " (" & sale.TaxRate.ToString("0.##") & "%)", UiTheme.FormatMoney(sale.TaxAmount), False))
            End If
            rows.Add(Pair("TOTAL", UiTheme.FormatMoney(sale.TotalAmount), True))
            rows.Add(Rule())

            If info(SettingsRepository.ReceiptFooter).Trim() <> "" Then
                rows.Add(Centered(info(SettingsRepository.ReceiptFooter), False))
            End If
            Return rows
        End Function

        Private Function Centered(text As String, bold As Boolean) As ReceiptRow
            Return New ReceiptRow With {.Kind = ReceiptRow.RowKind.Centered, .Left = text, .Bold = bold}
        End Function

        Private Function Pair(left As String, right As String, bold As Boolean) As ReceiptRow
            Return New ReceiptRow With {.Kind = ReceiptRow.RowKind.LeftRight, .Left = left, .Right = right, .Bold = bold}
        End Function

        Private Function Rule() As ReceiptRow
            Return New ReceiptRow With {.Kind = ReceiptRow.RowKind.Rule}
        End Function

    End Module

End Namespace
