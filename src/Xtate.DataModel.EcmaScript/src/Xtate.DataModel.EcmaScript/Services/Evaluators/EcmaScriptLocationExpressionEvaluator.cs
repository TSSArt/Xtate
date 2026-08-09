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

using System.Linq;
using Acornima.Ast;
using Xtate.Ancestor;
using Xtate.DataModel.EcmaScript.Internal;
using Xtate.DataTypes;
using Xtate.StateMachine;
using JintIdentifier = Acornima.Ast.Identifier;

namespace Xtate.DataModel.EcmaScript.Services;

public class EcmaScriptLocationExpressionEvaluator : ILocationEvaluator, ILocationExpression, IAncestorProvider
{
	private readonly EcmaScriptProgram? _declare;

	private readonly ILocationExpression _locationExpression;

	private readonly string? _name;

	private readonly EcmaScriptProgram _program;

	private readonly JsValue? _property;

	private readonly EcmaScriptProgram? _setter;

	public EcmaScriptLocationExpressionEvaluator(ILocationExpression locationExpression, EcmaScriptProgram program)
	{
		_locationExpression = locationExpression;
		_program = program;

		var expression = ((ExpressionStatement)program.Script.Program!.Body.Single()).Expression;

		switch (expression)
		{
			case null:
				_declare = null;
				_property = null;
				_name = null;
				_setter = null;

				break;

			case JintIdentifier identifier:
				_declare = new EcmaScriptProgram(Engine.PrepareScript($@"var {identifier.Name};"));
				_property = (JsValue)identifier.Name;
				_name = identifier.Name;
				_setter = null;

				break;

			case MemberExpression memberExpression:
				_declare = null;
				_property = null;
				_name = ((JintIdentifier)memberExpression.Property).Name;
				_setter = CreateSetter(locationExpression.Expression!);

				break;

			default:
				throw Infra.Unmatched(expression);
		}
	}

	public required Func<ValueTask<EcmaScriptEngine>> EngineFactory { private get; [SetByIoC] init; }

#region Interface IAncestorProvider

	object IAncestorProvider.Ancestor => _locationExpression;

#endregion

#region Interface ILocationEvaluator

	public async ValueTask<IObject> GetValue()
	{
		var engine = await EngineFactory().ConfigureAwait(false);

		return new EcmaScriptObject(await engine.Eval(_program).ConfigureAwait(false));
	}

	public ValueTask<string> GetName() => new(_name ?? throw new ExecutionException(Resources.Exception_NameOfLocationExpressionCantBeEvaluated));

	public async ValueTask SetValue(IObject value)
	{
		var engine = await EngineFactory().ConfigureAwait(false);
		var rightValue = value is EcmaScriptObject ecmaScriptObject ? ecmaScriptObject.JsValue : JsValue.FromObject(engine.JintEngine, value.ToObject());

		if (_property is not null)
		{
			engine.SetValue(_property, rightValue);
		}
		else if (_setter is not null)
		{
			var setter = await engine.Eval(_setter).ConfigureAwait(false);

			engine.Call(setter, rightValue);
		}
	}

#endregion

#region Interface ILocationExpression

	public string? Expression => _locationExpression.Expression;

#endregion

	public async ValueTask DeclareLocalVariable()
	{
		if (_declare is null)
		{
			throw new ExecutionException(Resources.Exception_InvalidLocalVariableName);
		}

		var engine = await EngineFactory().ConfigureAwait(false);

		await engine.Exec(_declare).ConfigureAwait(false);
	}

	private static EcmaScriptProgram CreateSetter(string locationExpression)
	{
		var valueParameter = @"__xv";

		while (locationExpression.Contains(valueParameter, StringComparison.Ordinal))
		{
			valueParameter = @$"{valueParameter}_{valueParameter.GetHashCode():x8}";
		}

		return new EcmaScriptProgram(Engine.PrepareScript($@"{valueParameter} => ({locationExpression} = {valueParameter})"));
	}
}
