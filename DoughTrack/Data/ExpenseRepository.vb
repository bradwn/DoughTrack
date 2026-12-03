Imports DoughTrack.Helpers
Imports DoughTrack.Models
Imports MySql.Data.MySqlClient

Namespace Data

    ''' <summary>
    ''' SQL for the expenses table. Today's Expense on the Dashboard reads this same table.
    ''' Nothing else points to an expense row, so deleting one is safe.
    ''' </summary>
    Public Module ExpenseRepository

        Private Const MaxAmount As Decimal = 99999999.99D

        ''' <summary>
        ''' Expenses matching the search text (category, description, or id), an optional category,
        ''' and an optional date range. Newest first.
        ''' </summary>
        Public Function Search(searchText As String, category As String,
                               fromDate As Date?, toDate As Date?) As List(Of Expense)
            Dim text As String = If(searchText, "").Trim()
            Const sql As String =
                "SELECT e.expense_id, e.expense_date, ec.category_name AS category, e.amount, e.description " &
                "FROM expenses e " &
                "INNER JOIN expense_categories ec ON ec.expense_category_id = e.expense_category_id " &
                "WHERE (@search = '' " &
                "       OR ec.category_name LIKE @pattern ESCAPE '\\' " &
                "       OR IFNULL(e.description, '') LIKE @pattern ESCAPE '\\' " &
                "       OR CAST(e.expense_id AS CHAR) = @search) " &
                "AND (@category = '' OR ec.category_name = @category) " &
                "AND (@fromDate IS NULL OR e.expense_date >= @fromDate) " &
                "AND (@toDate IS NULL OR e.expense_date <= @toDate) " &
                "ORDER BY e.expense_date DESC, e.expense_id DESC"

            Dim results As New List(Of Expense)
            Using conn As MySqlConnection = CreateConnection()
                conn.Open()
                Using cmd As New MySqlCommand(sql, conn)
                    cmd.Parameters.Add(Param("@search", MySqlDbType.VarChar, text))
                    cmd.Parameters.Add(Param("@pattern", MySqlDbType.VarChar, "%" & EscapeLike(text) & "%"))
                    cmd.Parameters.Add(Param("@category", MySqlDbType.VarChar, If(category, "").Trim()))
                    cmd.Parameters.Add(NullableDate("@fromDate", fromDate))
                    cmd.Parameters.Add(NullableDate("@toDate", toDate))
                    Using reader As MySqlDataReader = cmd.ExecuteReader()
                        While reader.Read()
                            results.Add(ReadExpense(reader))
                        End While
                    End Using
                End Using
            End Using
            Return results
        End Function

        ''' <summary>Distinct categories already used, for the filter and the add/edit drop-down.</summary>
        Public Function GetCategories() As List(Of String)
            Const sql As String =
                "SELECT ec.category_name FROM expense_categories ec " &
                "WHERE EXISTS (SELECT 1 FROM expenses e WHERE e.expense_category_id = ec.expense_category_id) " &
                "ORDER BY ec.category_name"
            Dim categories As New List(Of String)
            Using conn As MySqlConnection = CreateConnection()
                conn.Open()
                Using cmd As New MySqlCommand(sql, conn)
                    Using reader As MySqlDataReader = cmd.ExecuteReader()
                        While reader.Read()
                            categories.Add(reader.GetString(0))
                        End While
                    End Using
                End Using
            End Using
            Return categories
        End Function

        Public Function Add(expense As Expense) As Integer
            Validate(expense)
            Const sql As String =
                "INSERT INTO expenses (expense_date, expense_category_id, amount, description) " &
                "VALUES (@date, @categoryId, @amount, @description)"
            Dim newId As Integer
            Try
                ExecuteInTransaction(
                    Sub(conn, tx)
                        Using cmd As New MySqlCommand(sql, conn, tx)
                            AddExpenseParameters(cmd, expense, LookupRepository.ExpenseCategoryId(conn, tx, expense.Category))
                            cmd.ExecuteNonQuery()
                            newId = CInt(cmd.LastInsertedId)
                        End Using
                    End Sub)
            Catch ex As MySqlException When IsSchemaError(ex)
                Throw New InvalidOperationException(SchemaMigrationMessage, ex)
            End Try
            Return newId
        End Function

        Public Sub Update(expense As Expense)
            Validate(expense)
            Const sql As String =
                "UPDATE expenses SET expense_date = @date, expense_category_id = @categoryId, " &
                "amount = @amount, description = @description " &
                "WHERE expense_id = @id"
            Try
                ExecuteInTransaction(
                    Sub(conn, tx)
                        Using cmd As New MySqlCommand(sql, conn, tx)
                            AddExpenseParameters(cmd, expense, LookupRepository.ExpenseCategoryId(conn, tx, expense.Category))
                            cmd.Parameters.Add(Param("@id", MySqlDbType.Int32, expense.ExpenseId))
                            cmd.ExecuteNonQuery()
                        End Using
                    End Sub)
            Catch ex As MySqlException When IsSchemaError(ex)
                Throw New InvalidOperationException(SchemaMigrationMessage, ex)
            End Try
        End Sub

        ''' <summary>Deletes one expense. Safe because no other table references expenses.</summary>
        Public Sub Delete(expenseId As Integer)
            Const sql As String = "DELETE FROM expenses WHERE expense_id = @id"
            Using conn As MySqlConnection = CreateConnection()
                conn.Open()
                Using cmd As New MySqlCommand(sql, conn)
                    cmd.Parameters.Add(Param("@id", MySqlDbType.Int32, expenseId))
                    If cmd.ExecuteNonQuery() = 0 Then
                        Throw New InvalidOperationException("This expense no longer exists.")
                    End If
                End Using
            End Using
        End Sub

        ''' <summary>Business rules: date required, category required, amount greater than zero.</summary>
        Private Sub Validate(expense As Expense)
            If expense.ExpenseDate = Date.MinValue Then
                Throw New InvalidOperationException("Date is required.")
            End If
            If String.IsNullOrWhiteSpace(expense.Category) Then
                Throw New InvalidOperationException("Category is required.")
            End If
            If expense.Category.Trim().Length > 50 Then
                Throw New InvalidOperationException("Category must be 50 characters or fewer.")
            End If
            If expense.Amount <= 0D Then
                Throw New InvalidOperationException("Amount must be greater than zero.")
            End If
            If expense.Amount > MaxAmount Then
                Throw New InvalidOperationException("Amount is too large.")
            End If
            If If(expense.Description, "").Trim().Length > 255 Then
                Throw New InvalidOperationException("Description must be 255 characters or fewer.")
            End If
        End Sub

        Private Sub AddExpenseParameters(cmd As MySqlCommand, expense As Expense, categoryId As Integer)
            Dim description As String = If(expense.Description, "").Trim()
            cmd.Parameters.Add(Param("@date", MySqlDbType.Date, expense.ExpenseDate.Date))
            cmd.Parameters.Add(Param("@categoryId", MySqlDbType.Int32, categoryId))
            cmd.Parameters.Add(DecimalParam("@amount", UnitConverter.RoundMoney(expense.Amount), 2))
            cmd.Parameters.Add(Param("@description", MySqlDbType.VarChar,
                                     If(description = "", CObj(DBNull.Value), CObj(description))))
        End Sub

        Private Function ReadExpense(reader As MySqlDataReader) As Expense
            Return New Expense With {
                .ExpenseId = reader.GetInt32("expense_id"),
                .ExpenseDate = reader.GetDateTime("expense_date"),
                .Category = reader.GetString("category"),
                .Amount = reader.GetDecimal("amount"),
                .Description = If(reader.IsDBNull(reader.GetOrdinal("description")), "", reader.GetString("description"))
            }
        End Function

        Private Function NullableDate(name As String, value As Date?) As MySqlParameter
            Return Param(name, MySqlDbType.Date,
                         If(value.HasValue, CObj(value.Value.Date), CObj(DBNull.Value)))
        End Function

        Private Function EscapeLike(value As String) As String
            Return value.Replace("\", "\\").Replace("%", "\%").Replace("_", "\_")
        End Function

    End Module

End Namespace
