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

using System;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Xtate.Class;
using Xtate.DataTypes;
using Xtate.IoC;
using Xtate.Logging;
using Xtate.Persistence;
using Xtate.StateMachine;
using Xtate.StateMachineHost;
using Xtate.StateMachineHost.Services;
using IServiceProvider = Xtate.IoC.IServiceProvider;

namespace Xtate;

[InstantiatedByIoC]
public class XtateApplication(IServiceProvider serviceProvider) : IAsyncInitialization, IAsyncDisposable, IDisposable
{
	private readonly AsyncInit<XtateApplication, IStateMachineHost> _asyncHostInit = new(app => app.StartHost());

#region Interface IAsyncDisposable

	public async ValueTask DisposeAsync()
	{
		await DisposeAsyncCore().ConfigureAwait(false);

		Dispose(false);

		GC.SuppressFinalize(this);
	}

#endregion

#region Interface IAsyncInitialization

	public ValueTask InitializeAsync() => AsyncInit.For(this).Run(_asyncHostInit);

#endregion

#region Interface IDisposable

	public void Dispose()
	{
		Dispose(true);

		GC.SuppressFinalize(this);
	}

#endregion

	private async ValueTask<IStateMachineHost> StartHost()
	{
		var stateMachineHost = await serviceProvider.GetRequiredService<IStateMachineHost>().ConfigureAwait(false);

		await stateMachineHost.Start().ConfigureAwait(false);

		return stateMachineHost;
	}

	public ValueTask Stop() => _asyncHostInit.Value.Stop();

	public ValueTask Suspend() => (_asyncHostInit.Value as IPersistedStateMachineHost)?.Suspend() ?? throw new InvalidOperationException("Suspend is not supported by the current state machine host.");

	protected virtual void Dispose(bool disposing)
	{
		if (disposing)
		{
			Disposer.Dispose(serviceProvider);
		}
	}

	protected virtual ValueTask DisposeAsyncCore() => Disposer.DisposeAsync(serviceProvider);

	public static ValueTask<XtateApplication> Start() => CreateBuilder().Start();

	public static XtateApplicationBuilder CreateBuilder() => new();

	/// <summary>Logger that writes through the logging configured for this application.</summary>
	public ValueTask<ILogger<TSource>> GetLogger<TSource>() => serviceProvider.GetRequiredService<ILogger<TSource>>();

	public StateMachineFluentBuilder.StateMachineFluentBuilder CreateStateMachineBuilder() => serviceProvider.GetRequiredServiceSync<StateMachineFluentBuilder.StateMachineFluentBuilder>();

	/// <summary>
	///     How a machine the host starts or executes runs. Untrusted (the default) it may only run I/O-bound tasks; trusted
	///     (<c>trusted: true</c>) it keeps the permissions of the host, so it may start other machines (<c>&lt;start&gt;</c>).
	/// </summary>
	private static SecurityContextType GetSecurityContextType(bool trusted) => trusted ? SecurityContextType.NewTrustedStateMachine : SecurityContextType.NewStateMachine;

	private ValueTask<IStateMachineScopeManager> GetStateMachineScopeManager() => serviceProvider.GetRequiredService<IStateMachineScopeManager>();

	public async ValueTask<DataModelValue> ExecuteStateMachine(IStateMachine stateMachine,
															   DataModelValue arguments = default,
															   SessionId? sessionId = null,
															   Uri? location = null,
															   bool trusted = false)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new RuntimeStateMachine(stateMachine) { SessionId = sessionId!, Location = location!, Arguments = arguments };

		return await stateMachineScopeManager.Execute(stateMachineClass, GetSecurityContextType(trusted)).ConfigureAwait(false);
	}

	public async ValueTask<StateMachineResult> StartStateMachine(IStateMachine stateMachine,
																 DataModelValue arguments = default,
																 SessionId? sessionId = null,
																 Uri? location = null,
																 bool trusted = false)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new RuntimeStateMachine(stateMachine) { SessionId = sessionId!, Location = location!, Arguments = arguments };

		return await stateMachineScopeManager.Start(stateMachineClass, GetSecurityContextType(trusted)).ConfigureAwait(false);
	}

	public async ValueTask<DataModelValue> ExecuteStateMachine(Uri location, DataModelValue arguments = default, SessionId? sessionId = null, bool trusted = false)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new LocationStateMachine(location) { SessionId = sessionId!, Arguments = arguments };

		return await stateMachineScopeManager.Execute(stateMachineClass, GetSecurityContextType(trusted)).ConfigureAwait(false);
	}

	public async ValueTask<StateMachineResult> StartStateMachine(Uri location, DataModelValue arguments = default, SessionId? sessionId = null, bool trusted = false)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new LocationStateMachine(location) { SessionId = sessionId!, Arguments = arguments };

		return await stateMachineScopeManager.Start(stateMachineClass, GetSecurityContextType(trusted)).ConfigureAwait(false);
	}

	public async ValueTask<DataModelValue> ExecuteStateMachine(string scxml,
															   DataModelValue arguments = default,
															   SessionId? sessionId = null,
															   Uri? location = null,
															   bool trusted = false)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new ScxmlStringStateMachine(scxml) { SessionId = sessionId!, Location = location!, Arguments = arguments };

		return await stateMachineScopeManager.Execute(stateMachineClass, GetSecurityContextType(trusted)).ConfigureAwait(false);
	}

	public async ValueTask<StateMachineResult> StartStateMachine(string scxml,
																 DataModelValue arguments = default,
																 SessionId? sessionId = null,
																 Uri? location = null,
																 bool trusted = false)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new ScxmlStringStateMachine(scxml) { SessionId = sessionId!, Location = location!, Arguments = arguments };

		return await stateMachineScopeManager.Start(stateMachineClass, GetSecurityContextType(trusted)).ConfigureAwait(false);
	}

	public async ValueTask DestroyStateMachine(SessionId sessionId)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		await stateMachineScopeManager.Destroy(sessionId).ConfigureAwait(false);
	}
}
