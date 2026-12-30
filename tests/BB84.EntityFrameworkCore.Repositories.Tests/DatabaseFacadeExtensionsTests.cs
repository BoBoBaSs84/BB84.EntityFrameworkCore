// Copyright: 2024 Robert Peter Meyer
// License: MIT
//
// This source code is licensed under the MIT license found in the
// LICENSE file in the root directory of this source tree.
using System.Data;

using BB84.EntityFrameworkCore.Repositories.SqlServer.Extensions;
using BB84.EntityFrameworkCore.Repositories.Tests.Persistence;

using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BB84.EntityFrameworkCore.Repositories.Tests;

[TestClass]
public sealed class DatabaseFacadeExtensionsTests : UnitTestBase
{
	private const string Schema = TestDbContext.DefaultSchema;
	private const string GetScalarValueFunctionName = "fn_GetScalarValue";
	private const string GetTableValuesFunctionName = "fn_GetTableValues";
	private const string GetValuesProcedureName = "sp_GetValues";
	private const string SetValueProcedureName = "sp_SetValue";
	private const string BracketProcedureName = "sp_Odd]Name";
	private const string EscapedBracketProcedureName = "sp_Odd]]Name";
	private const string CanaryTableName = "InjectionCanary";
	private const string IdListTypeName = "IdList";
	private const string GetIdsProcedureName = "sp_GetIds";
	private const string CountIdsProcedureName = "sp_CountIds";
	private const string GetIdsFunctionName = "fn_GetIds";
	private const string CountIdsFunctionName = "fn_CountIds";
	private readonly CancellationToken _testToken = CancellationToken.None;

	[ClassInitialize]
	public static void ClassInitialize(TestContext context)
	{
		using TestDbContext dbContext = GetTestContext();

		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE FUNCTION [{Schema}].[{GetScalarValueFunctionName}](@Input INT)
      RETURNS INT
      AS
      BEGIN
        RETURN @Input * 2;
      END
      """);

		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE FUNCTION [{Schema}].[{GetTableValuesFunctionName}](@Count INT)
      RETURNS TABLE
      AS
      RETURN
      (
        SELECT TOP (@Count) [Value] = 1
        FROM sys.objects
      )
      """);

		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE PROCEDURE [{Schema}].[{GetValuesProcedureName}]
        @Input INT
      AS
      BEGIN
        SELECT [Value] = @Input;
      END
      """);

		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE PROCEDURE [{Schema}].[{SetValueProcedureName}]
        @Input INT,
        @Output INT OUTPUT
      AS
      BEGIN
        SET @Output = @Input * 3;
      END
      """);

		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE PROCEDURE [{Schema}].[{EscapedBracketProcedureName}]
        @Input INT
      AS
      BEGIN
        SELECT [Value] = @Input;
      END
      """);

		_ = dbContext.Database.ExecuteSqlRaw($"CREATE TABLE [{Schema}].[{CanaryTableName}] ([Id] INT NOT NULL)");

		_ = dbContext.Database.ExecuteSqlRaw($"CREATE TYPE [{Schema}].[{IdListTypeName}] AS TABLE ([Id] INT NOT NULL)");

		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE PROCEDURE [{Schema}].[{GetIdsProcedureName}]
        @Ids [{Schema}].[{IdListTypeName}] READONLY
      AS
      BEGIN
        SELECT [Value] = [Id] FROM @Ids;
      END
      """);

		// Copies the rows, so the rows-affected count tells how many arrived.
		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE PROCEDURE [{Schema}].[{CountIdsProcedureName}]
        @Ids [{Schema}].[{IdListTypeName}] READONLY
      AS
      BEGIN
        DECLARE @Copy TABLE ([Id] INT NOT NULL);
        INSERT INTO @Copy ([Id]) SELECT [Id] FROM @Ids;
      END
      """);

		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE FUNCTION [{Schema}].[{GetIdsFunctionName}](@Ids [{Schema}].[{IdListTypeName}] READONLY)
      RETURNS TABLE
      AS
      RETURN
      (
        SELECT [Value] = [Id] FROM @Ids
      )
      """);

		_ = dbContext.Database.ExecuteSqlRaw($"""
      CREATE FUNCTION [{Schema}].[{CountIdsFunctionName}](@Ids [{Schema}].[{IdListTypeName}] READONLY)
      RETURNS INT
      AS
      BEGIN
        RETURN (SELECT COUNT(*) FROM @Ids);
      END
      """);
	}

	[ClassCleanup]
	public static void ClassCleanup()
	{
		using TestDbContext dbContext = GetTestContext();

		_ = dbContext.Database.ExecuteSqlRaw($"DROP FUNCTION IF EXISTS [{Schema}].[{GetScalarValueFunctionName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP FUNCTION IF EXISTS [{Schema}].[{GetTableValuesFunctionName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP PROCEDURE IF EXISTS [{Schema}].[{GetValuesProcedureName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP PROCEDURE IF EXISTS [{Schema}].[{SetValueProcedureName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP PROCEDURE IF EXISTS [{Schema}].[{EscapedBracketProcedureName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP TABLE IF EXISTS [{Schema}].[{CanaryTableName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP PROCEDURE IF EXISTS [{Schema}].[{GetIdsProcedureName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP PROCEDURE IF EXISTS [{Schema}].[{CountIdsProcedureName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP FUNCTION IF EXISTS [{Schema}].[{GetIdsFunctionName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP FUNCTION IF EXISTS [{Schema}].[{CountIdsFunctionName}]");
		_ = dbContext.Database.ExecuteSqlRaw($"DROP TYPE IF EXISTS [{Schema}].[{IdListTypeName}]");
	}

	/// <summary>
	/// A closing bracket in the name must not end the delimited identifier: the whole string
	/// is one (missing) object name, so the statement smuggled after it never runs.
	/// </summary>
	[TestMethod]
	public void ExecuteProcedureShouldNotRunSqlInjectedThroughTheName()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 1 };
		string name = $"{GetValuesProcedureName}]; DROP TABLE [{Schema}].[{CanaryTableName}];--";

		_ = Assert.ThrowsExactly<SqlException>(() => DbContext.Database.ExecuteProcedure(Schema, name, [input]));

		Assert.IsTrue(CanaryExists(), "the injected DROP TABLE must not have run");
	}

	/// <inheritdoc cref="ExecuteProcedureShouldNotRunSqlInjectedThroughTheName"/>
	[TestMethod]
	public void ExecuteScalarFunctionShouldNotRunSqlInjectedThroughTheSchema()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 1 };
		string schema = $"{Schema}].[{GetScalarValueFunctionName}](1); DROP TABLE [{Schema}].[{CanaryTableName}];--";

		_ = Assert.ThrowsExactly<SqlException>(() => DbContext.Database.ExecuteScalarFunction<int>(schema, GetScalarValueFunctionName, [input]));

		Assert.IsTrue(CanaryExists(), "the injected DROP TABLE must not have run");
	}

	/// <summary>
	/// An object whose real name contains a closing bracket is still reachable.
	/// </summary>
	[TestMethod]
	public void ExecuteProcedureShouldReachAnObjectWithABracketInItsName()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 21 };

		IReadOnlyList<int> result = DbContext.Database
			.ExecuteProcedure<int>(Schema, BracketProcedureName, [input]);

		Assert.HasCount(1, result);
		Assert.AreEqual(21, result[0]);
	}

	private bool CanaryExists()
		=> DbContext.Database
			.SqlQueryRaw<int>($"SELECT [Value] = CASE WHEN OBJECT_ID(N'[{Schema}].[{CanaryTableName}]', N'U') IS NULL THEN 0 ELSE 1 END")
			.Single() == 1;

	[TestMethod]
	public void ExecuteScalarFunctionTest()
	{
		IEnumerable<SqlParameter> sqlParameters = [new("@Input", SqlDbType.Int) { Value = 5 }];

		int result = DbContext.Database
			.ExecuteScalarFunction<int>(Schema, GetScalarValueFunctionName, sqlParameters);

		Assert.AreEqual(10, result);
	}

	[TestMethod]
	public async Task ExecuteScalarFunctionAsyncTest()
	{
		IEnumerable<SqlParameter> sqlParameters = [new("@Input", SqlDbType.Int) { Value = 7 }];

		int result = await DbContext.Database
			.ExecuteScalarFunctionAsync<int>(Schema, GetScalarValueFunctionName, sqlParameters, _testToken)
			.ConfigureAwait(false);

		Assert.AreEqual(14, result);
	}

	[TestMethod]
	public void ExecuteTableFunctionTest()
	{
		IEnumerable<SqlParameter> sqlParameters = [new("@Count", SqlDbType.Int) { Value = 3 }];

		IReadOnlyList<int> result = DbContext.Database
			.ExecuteTableFunction<int>(Schema, GetTableValuesFunctionName, sqlParameters);

		Assert.HasCount(3, result);
	}

	[TestMethod]
	public async Task ExecuteTableFunctionAsyncTest()
	{
		IEnumerable<SqlParameter> sqlParameters = [new("@Count", SqlDbType.Int) { Value = 2 }];

		IReadOnlyList<int> result = await DbContext.Database
			.ExecuteTableFunctionAsync<int>(Schema, GetTableValuesFunctionName, sqlParameters, _testToken)
			.ConfigureAwait(false);

		Assert.HasCount(2, result);
	}

	[TestMethod]
	public void ExecuteProcedureWithResultTest()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 42 };

		IReadOnlyList<int> result = DbContext.Database
			.ExecuteProcedure<int>(Schema, GetValuesProcedureName, [input]);

		Assert.HasCount(1, result);
		Assert.AreEqual(42, result[0]);
	}

	[TestMethod]
	public async Task ExecuteProcedureWithResultAsyncTest()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 99 };

		IReadOnlyList<int> result = await DbContext.Database
			.ExecuteProcedureAsync<int>(Schema, GetValuesProcedureName, [input], cancellationToken: _testToken)
			.ConfigureAwait(false);

		Assert.HasCount(1, result);
		Assert.AreEqual(99, result[0]);
	}

	[TestMethod]
	public void ExecuteProcedureWithOutputParameterTest()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 4 };
		SqlParameter output = new("@Output", SqlDbType.Int) { Direction = ParameterDirection.Output };
		_ = DbContext.Database
			.ExecuteProcedure<int>(Schema, SetValueProcedureName, [input, output]);

		Assert.AreEqual(12, output.Value);
	}

	[TestMethod]
	public async Task ExecuteProcedureWithOutputParameterAsyncTest()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 5 };
		SqlParameter output = new("@Output", SqlDbType.Int) { Direction = ParameterDirection.Output };
		_ = await DbContext.Database
			.ExecuteProcedureAsync<int>(Schema, SetValueProcedureName, [input, output], _testToken)
			.ConfigureAwait(false);

		Assert.AreEqual(15, output.Value);
	}

	[TestMethod]
	public void ExecuteProcedureNonQueryTest()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 1 };

		int rowsAffected = DbContext.Database
			.ExecuteProcedure(Schema, GetValuesProcedureName, [input]);

		Assert.AreEqual(-1, rowsAffected);
	}

	[TestMethod]
	public async Task ExecuteProcedureNonQueryAsyncTest()
	{
		SqlParameter input = new("@Input", SqlDbType.Int) { Value = 1 };

		int rowsAffected = await DbContext.Database
			.ExecuteProcedureAsync(Schema, GetValuesProcedureName, [input], _testToken)
			.ConfigureAwait(false);

		Assert.AreEqual(-1, rowsAffected);
	}

	/// <summary>
	/// A hand-built structured parameter reaches the server unchanged, without the factory.
	/// </summary>
	[TestMethod]
	public void ExecuteProcedureWithTableValuedParameterTest()
	{
		using DataTable rows = CreateIdRows(3, 1, 2);
		SqlParameter ids = new("@Ids", SqlDbType.Structured) { TypeName = $"{Schema}.{IdListTypeName}", Value = rows };

		IReadOnlyList<int> result = DbContext.Database
			.ExecuteProcedure<int>(Schema, GetIdsProcedureName, [ids]);

		int[] expected = [1, 2, 3];
		CollectionAssert.AreEquivalent(expected, result.ToArray());
	}

	[TestMethod]
	public async Task ExecuteProcedureWithTableValuedParameterAsyncTest()
	{
		using DataTable rows = CreateIdRows(4, 5);
		SqlParameter ids = SqlParameterFactory.CreateTableValued("@Ids", Schema, IdListTypeName, rows);

		IReadOnlyList<int> result = await DbContext.Database
			.ExecuteProcedureAsync<int>(Schema, GetIdsProcedureName, [ids], _testToken)
			.ConfigureAwait(false);

		int[] expected = [4, 5];
		CollectionAssert.AreEquivalent(expected, result.ToArray());
	}

	[TestMethod]
	public void ExecuteProcedureNonQueryWithTableValuedParameterTest()
	{
		using DataTable rows = CreateIdRows(1, 2, 3);
		SqlParameter ids = SqlParameterFactory.CreateTableValued("@Ids", Schema, IdListTypeName, rows);

		int rowsAffected = DbContext.Database
			.ExecuteProcedure(Schema, CountIdsProcedureName, [ids]);

		Assert.AreEqual(3, rowsAffected);
	}

	[TestMethod]
	public async Task ExecuteProcedureNonQueryWithTableValuedParameterAsyncTest()
	{
		using DataTable rows = CreateIdRows(1, 2);
		SqlParameter ids = SqlParameterFactory.CreateTableValued("@Ids", Schema, IdListTypeName, rows);

		int rowsAffected = await DbContext.Database
			.ExecuteProcedureAsync(Schema, CountIdsProcedureName, [ids], _testToken)
			.ConfigureAwait(false);

		Assert.AreEqual(2, rowsAffected);
	}

	[TestMethod]
	public void ExecuteProcedureWithEmptyTableValuedParameterTest()
	{
		using DataTable rows = CreateIdRows();
		SqlParameter ids = SqlParameterFactory.CreateTableValued("@Ids", Schema, IdListTypeName, rows);

		IReadOnlyList<int> result = DbContext.Database
			.ExecuteProcedure<int>(Schema, GetIdsProcedureName, [ids]);

		Assert.IsEmpty(result);
	}

	/// <summary>
	/// T-SQL user-defined functions accept table-valued parameters; only CLR functions do not.
	/// </summary>
	[TestMethod]
	public void ExecuteTableFunctionWithTableValuedParameterTest()
	{
		using DataTable rows = CreateIdRows(7, 8);
		SqlParameter ids = SqlParameterFactory.CreateTableValued("@Ids", Schema, IdListTypeName, rows);

		IReadOnlyList<int> result = DbContext.Database
			.ExecuteTableFunction<int>(Schema, GetIdsFunctionName, [ids]);

		int[] expected = [7, 8];
		CollectionAssert.AreEquivalent(expected, result.ToArray());
	}

	/// <inheritdoc cref="ExecuteTableFunctionWithTableValuedParameterTest"/>
	[TestMethod]
	public void ExecuteScalarFunctionWithTableValuedParameterTest()
	{
		using DataTable rows = CreateIdRows(1, 2, 3, 4);
		SqlParameter ids = SqlParameterFactory.CreateTableValued("@Ids", Schema, IdListTypeName, rows);

		int result = DbContext.Database
			.ExecuteScalarFunction<int>(Schema, CountIdsFunctionName, [ids]);

		Assert.AreEqual(4, result);
	}

	private static DataTable CreateIdRows(params int[] ids)
	{
		DataTable table = new() { Locale = System.Globalization.CultureInfo.InvariantCulture };
		_ = table.Columns.Add("Id", typeof(int));

		foreach (int id in ids)
			_ = table.Rows.Add(id);

		return table;
	}
}
