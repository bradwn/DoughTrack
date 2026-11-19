
Imports DoughTrack.Helpers

''' <summary>One inventory workspace containing stock levels, stock-in and low-stock monitoring.</summary>
Public Class InventoryView
    Inherits UserControl

    Public Sub New()
        Dock = DockStyle.Fill
        BackColor = UiTheme.Content
        Padding = New Padding(4)

        Dim tabs As New TabControl With {
            .Dock = DockStyle.Fill,
            .Font = New Font("Segoe UI", 10.0!, FontStyle.Bold)
        }

        Dim stocks As New TabPage("Stocks") With {.BackColor = UiTheme.Content}
        Dim stockIn As New TabPage("Stock-In") With {.BackColor = UiTheme.Content}
        Dim lowStock As New TabPage("Low Stocks") With {.BackColor = UiTheme.Content}

        stocks.Controls.Add(New StocksView() With {.Dock = DockStyle.Fill})
        stockIn.Controls.Add(New StockInView() With {.Dock = DockStyle.Fill})
        lowStock.Controls.Add(New LowStockView() With {.Dock = DockStyle.Fill})

        tabs.TabPages.AddRange(New TabPage() {stocks, stockIn, lowStock})
        Controls.Add(tabs)
        UiTheme.StyleInputs(Me)
    End Sub
End Class
