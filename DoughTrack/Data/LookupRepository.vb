Imports MySql.Data.MySqlClient

Namespace Data

    ''' <summary>
    ''' Finds (or creates) the id of a value in a lookup table: roles, units, and the
    ''' menu, inventory and expense categories. Call it with the connection and
    ''' transaction of the save that needs the id, so everything commits or rolls back together.
    ''' Table and column names below are fixed text in this file, never user input.
    ''' Text values are matched case-insensitively (the tables use utf8mb4_unicode_ci).
    ''' </summary>
    Friend Module LookupRepository

        Friend Function MenuCategoryId(conn As MySqlConnection, tx As MySqlTransaction, name As String) As Integer
            Return GetOrCreate(conn, tx, "menu_categories", "menu_category_id", "category_name", name, 50, "Category")
        End Function

        Friend Function ExpenseCategoryId(conn As MySqlConnection, tx As MySqlTransaction, name As String) As Integer
            Return GetOrCreate(conn, tx, "expense_categories", "expense_category_id", "category_name", name, 50, "Category")
        End Function

        Friend Function UnitId(conn As MySqlConnection, tx As MySqlTransaction, code As String) As Integer
            Return GetOrCreate(conn, tx, "units", "unit_id", "unit_code", code, 10, "Unit")
        End Function

        ''' <summary>Inventory categories can be added from the Stocks screen, like menu categories.</summary>
        Friend Function InventoryCategoryId(conn As MySqlConnection, tx As MySqlTransaction, name As String) As Integer
            Return GetOrCreate(conn, tx, "inventory_categories", "inventory_category_id", "category_name", name, 50, "Category")
        End Function

        ''' <summary>All inventory categories, for drop-downs and filters.</summary>
        Friend Function GetInventoryCategories() As List(Of String)
            Return ReadList("SELECT category_name FROM inventory_categories ORDER BY category_name")
        End Function

        ''' <summary>All units, for drop-downs.</summary>
        Friend Function GetUnits() As List(Of String)
            Return ReadList("SELECT unit_code FROM units ORDER BY unit_id")
        End Function

        Private Function ReadList(sql As String) As List(Of String)
            Dim values As New List(Of String)
            For Each row As DataRow In DatabaseHelper.FillTable(sql).Rows
                values.Add(Convert.ToString(row(0)))
            Next
            Return values
        End Function

        ''' <summary>Roles are fixed (Admin, Cashier). Never created from the app.</summary>
        Friend Function RoleId(conn As MySqlConnection, tx As MySqlTransaction, name As String) As Integer
            Dim id As Integer = Find(conn, tx, "roles", "role_id", "role_name", If(name, "").Trim())
            If id = 0 Then Throw New ArgumentException("Role must be Admin or Cashier.")
            Return id
        End Function

        Private Function GetOrCreate(conn As MySqlConnection, tx As MySqlTransaction,
                                     table As String, idColumn As String, valueColumn As String,
                                     value As String, maxLength As Integer, label As String) As Integer
            Dim text As String = If(value, "").Trim()
            If text = "" Then Throw New InvalidOperationException(label & " is required.")
            If text.Length > maxLength Then
                Throw New InvalidOperationException(label & " must be " & maxLength.ToString() & " characters or fewer.")
            End If

            Dim id As Integer = Find(conn, tx, table, idColumn, valueColumn, text)
            If id > 0 Then Return id

            Dim insertSql As String = "INSERT INTO " & table & " (" & valueColumn & ") VALUES (@value)"
            Try
                Using cmd As New MySqlCommand(insertSql, conn, tx)
                    cmd.Parameters.Add(DatabaseHelper.Param("@value", MySqlDbType.VarChar, text))
                    cmd.ExecuteNonQuery()
                    id = CInt(cmd.LastInsertedId)
                End Using
            Catch ex As MySqlException When ex.Number = 1062
                ' Someone else added the same value a moment ago. Read it back.
                id = Find(conn, tx, table, idColumn, valueColumn, text)
                If id <= 0 Then Throw
            End Try
            Return id
        End Function

        Private Function Find(conn As MySqlConnection, tx As MySqlTransaction,
                              table As String, idColumn As String, valueColumn As String,
                              text As String) As Integer
            Dim sql As String = "SELECT " & idColumn & " FROM " & table & " WHERE " & valueColumn & " = @value"
            Using cmd As New MySqlCommand(sql, conn, tx)
                cmd.Parameters.Add(DatabaseHelper.Param("@value", MySqlDbType.VarChar, text))
                Dim found As Object = cmd.ExecuteScalar()
                If found Is Nothing OrElse IsDBNull(found) Then Return 0
                Return Convert.ToInt32(found)
            End Using
        End Function

    End Module

End Namespace
