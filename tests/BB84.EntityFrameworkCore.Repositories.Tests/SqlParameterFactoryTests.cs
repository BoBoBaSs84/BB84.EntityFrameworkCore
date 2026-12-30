// Copyright: 2024 Robert Peter Meyer
// License: MIT
//
// This source code is licensed under the MIT license found in the
// LICENSE file in the root directory of this source tree.
using System.Data;

using BB84.EntityFrameworkCore.Repositories.SqlServer.Extensions;

using Microsoft.Data.SqlClient;

namespace BB84.EntityFrameworkCore.Repositories.Tests;

/// <summary>
/// Covers <see cref="SqlParameterFactory"/>. Needs no container: nothing here opens a connection.
/// <see cref="DatabaseFacadeExtensionsTests"/> sends the parameters it builds to the server.
/// </summary>
[TestClass]
public sealed class SqlParameterFactoryTests
{
	[TestMethod]
	public void CreateTableValuedShouldBuildAStructuredInputParameter()
	{
		using DataTable rows = new() { Locale = System.Globalization.CultureInfo.InvariantCulture };

		SqlParameter parameter = SqlParameterFactory.CreateTableValued("@Ids", "dbo", "IdList", rows);

		Assert.AreEqual("@Ids", parameter.ParameterName);
		Assert.AreEqual(SqlDbType.Structured, parameter.SqlDbType);
		Assert.AreEqual(ParameterDirection.Input, parameter.Direction);
		Assert.AreEqual("[dbo].[IdList]", parameter.TypeName);
		Assert.AreSame(rows, parameter.Value);
	}

	[TestMethod]
	[DataRow(null)]
	[DataRow("")]
	[DataRow(" ")]
	public void CreateTableValuedShouldRejectABlankName(string? name)
	{
		using DataTable rows = new() { Locale = System.Globalization.CultureInfo.InvariantCulture };

		ArgumentException exception = Assert.Throws<ArgumentException>(
			() => SqlParameterFactory.CreateTableValued(name!, "dbo", "IdList", rows));

		Assert.AreEqual("name", exception.ParamName);
	}

	[TestMethod]
	[DataRow(null, "IdList", "schema")]
	[DataRow(" ", "IdList", "schema")]
	[DataRow("dbo", null, "typeName")]
	[DataRow("dbo", " ", "typeName")]
	public void CreateTableValuedShouldRejectABlankType(string? schema, string? typeName, string expectedParamName)
	{
		using DataTable rows = new() { Locale = System.Globalization.CultureInfo.InvariantCulture };

		ArgumentException exception = Assert.Throws<ArgumentException>(
			() => SqlParameterFactory.CreateTableValued("@Ids", schema!, typeName!, rows));

		Assert.AreEqual(expectedParamName, exception.ParamName);
	}

	[TestMethod]
	public void CreateTableValuedShouldRejectNullRows()
	{
		ArgumentNullException exception = Assert.ThrowsExactly<ArgumentNullException>(
			() => SqlParameterFactory.CreateTableValued("@Ids", "dbo", "IdList", null!));

		Assert.AreEqual("rows", exception.ParamName);
	}
}
