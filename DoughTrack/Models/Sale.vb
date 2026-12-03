Namespace Models

    ''' <summary>
    ''' One row of the sales table.
    ''' </summary>
    Public Class Sale
        Public Property SaleId As Integer
        Public Property SaleDateTime As DateTime
        ''' <summary>Total the customer pays: Subtotal + TaxAmount.</summary>
        Public Property TotalAmount As Decimal

        ''' <summary>Sum of the lines, before tax.</summary>
        Public Property Subtotal As Decimal

        ''' <summary>Tax rate (percent) this sale was made with. Saved on the sale.</summary>
        Public Property TaxRate As Decimal

        Public Property TaxAmount As Decimal

        ''' <summary>Full name of the user who made the sale (for the receipt).</summary>
        Public Property CashierName As String = ""
        Public Property UserId As Integer

        ''' <summary>Line summary built from the quantities and names saved on the sale.</summary>
        Public Property ItemSummary As String

        Public Property Lines As New List(Of SaleItem)
    End Class

End Namespace
