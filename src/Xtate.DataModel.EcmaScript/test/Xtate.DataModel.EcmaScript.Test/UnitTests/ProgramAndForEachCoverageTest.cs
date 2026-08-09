// Copyright © 2019-2026 Sergii Artemenko
// 
// This file is part of the Xtate project. <https://xtate.net/>
// 
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as published
// by the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
// 
// You should have received a copy of the GNU Affero General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System.Collections.Immutable;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Xtate.DataModel.EcmaScript.Services;
using Xtate.DataTypes;
using Xtate.StateMachine;

namespace Xtate.DataModel.EcmaScript.Test.UnitTests;

[TestClass]
public class ProgramAndForEachCoverageTest
{
	[TestMethod]
	public void LocationParserAcceptsIdentifiersAndMembersAndRejectsOtherProgramShapes()
	{
		Assert.IsFalse(EcmaScriptProgram.ParseLocation("item").HasErrors);
		Assert.IsFalse(EcmaScriptProgram.ParseLocation("item.value").HasErrors);
		Assert.IsTrue(EcmaScriptProgram.ParseLocation("item + 1").HasErrors);
		Assert.IsTrue(EcmaScriptProgram.ParseLocation("item; other").HasErrors);
		Assert.IsTrue(EcmaScriptProgram.ParseLocation(string.Empty).HasErrors);
		Assert.IsTrue(EcmaScriptProgram.ParseLocation("let = ;").HasErrors);
	}

	[TestMethod]
	public async Task ForEachEvaluatorDeclaresItemAndOptionalIndexAsLocalVariables()
	{
		var dataModel = new DataModelList();
		var engine = new EcmaScriptEngine
					 {
						 DataModelController = Mock.Of<IDataModelController>(controller => controller.DataModel == dataModel),
						 InStateController = Mock.Of<IInStateController>()
					 };
		var item = CreateLocation(engine, name: "item");
		var index = CreateLocation(engine, name: "index");
		var values = new ArraySource([new DataModelValue("first"), new DataModelValue("second")]);

		await new EcmaScriptForEachEvaluator(new ForEachSource(values, item, index)).Execute();

		Assert.AreEqual(expected: "second", (await item.GetValue()).ToObject());
		Assert.AreEqual(expected: 1d, (await index.GetValue()).ToObject());
		Assert.IsFalse(dataModel.ContainsKey(key: "item", caseInsensitive: false));
		Assert.IsFalse(dataModel.ContainsKey(key: "index", caseInsensitive: false));

		var itemWithoutIndex = CreateLocation(engine, name: "otherItem");
		await new EcmaScriptForEachEvaluator(new ForEachSource(values, itemWithoutIndex, index: null)).Execute();
		Assert.AreEqual(expected: "second", (await itemWithoutIndex.GetValue()).ToObject());
	}

	private static EcmaScriptLocationExpressionEvaluator CreateLocation(EcmaScriptEngine engine, string name) =>
		new(Mock.Of<ILocationExpression>(expression => expression.Expression == name), EcmaScriptProgram.ParseScript(name))
		{
			EngineFactory = () => new ValueTask<EcmaScriptEngine>(engine)
		};

	private sealed class ArraySource(IObject[] values) : IValueExpression, IArrayEvaluator
	{
	#region Interface IArrayEvaluator

		public ValueTask<IObject[]> EvaluateArray() => new(values);

	#endregion

	#region Interface IValueExpression

		public string Expression => "[]";

	#endregion
	}

	private sealed class ForEachSource(IValueExpression array, ILocationExpression item, ILocationExpression? index) : IForEach
	{
	#region Interface IForEach

		public IValueExpression Array => array;

		public ILocationExpression Item => item;

		public ILocationExpression? Index => index;

		public ImmutableArray<IExecutableEntity> Action => [];

	#endregion
	}
}
