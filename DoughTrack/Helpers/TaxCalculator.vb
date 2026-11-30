Namespace Helpers

    ''' <summary>
    ''' Tax is added on top of the item prices:
    '''   tax = subtotal x rate / 100 (rounded to centavos), total = subtotal + tax.
    ''' The same rule is used by the Sales screen, the saved sale, the sales history and the receipt.
    ''' </summary>
    Public Module TaxCalculator

        Public Function TaxFor(subtotal As Decimal, ratePercent As Decimal) As Decimal
            If ratePercent <= 0D Then Return 0D
            Return UnitConverter.RoundMoney(subtotal * ratePercent / 100D)
        End Function

        Public Function TotalWithTax(subtotal As Decimal, ratePercent As Decimal) As Decimal
            Return subtotal + TaxFor(subtotal, ratePercent)
        End Function

    End Module

End Namespace
