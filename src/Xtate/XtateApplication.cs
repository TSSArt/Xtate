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
using Xtate.Security;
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

	/// <summary>
	///     Completes when the server that runs the program, such as IIS, asks it to stop. The program then ends
	///     the application: with <see cref="Suspend" /> when the state machines are persisted and the next process resumes
	///     them,
	///     otherwise with <see cref="Stop" />, which destroys them and their persisted state. In IIS it also completes when
	///     the
	///     program itself stops the application. Without such a server it never completes.
	/// </summary>
	public async Task WaitForStopRequest()
	{
		var stopRequest = await serviceProvider.GetRequiredService<StopRequest>().ConfigureAwait(false);

		await stopRequest.Wait().ConfigureAwait(false);
	}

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

	private ValueTask<IStateMachineScopeManager> GetStateMachineScopeManager() => serviceProvider.GetRequiredService<IStateMachineScopeManager>();

	// The securityContext parameter of the methods below: the permissions the state machine runs with. Not given, it is
	// SecurityContext.Restricted: the machine reaches nothing outside the process and no other state machine by itself.
	// SecurityContext.Standard reaches outside the process; SecurityContext.FullAccess is a trusted machine, with the
	// permissions of the host. SecurityContext.Create gives any other set.
	// The hostData parameter: the host data of the machine (an object, IStateMachineHostData, _x.host). Every machine it
	// invokes or starts inherits it, and the machine itself cannot change it.

	public async ValueTask<DataModelValue> ExecuteStateMachine(IStateMachine stateMachine,
															   DataModelValue arguments = default,
															   SessionId? sessionId = null,
															   Uri? location = null,
															   SecurityContext? securityContext = null,
															   DataModelValue hostData = default)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new RuntimeStateMachine(stateMachine) { SessionId = sessionId!, Location = location!, Arguments = arguments, HostData = hostData };

		return await stateMachineScopeManager.Execute(stateMachineClass, securityContext ?? SecurityContext.Restricted).ConfigureAwait(false);
	}

	public async ValueTask<StateMachineResult> StartStateMachine(IStateMachine stateMachine,
																 DataModelValue arguments = default,
																 SessionId? sessionId = null,
																 Uri? location = null,
																 SecurityContext? securityContext = null,
																 DataModelValue hostData = default)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new RuntimeStateMachine(stateMachine) { SessionId = sessionId!, Location = location!, Arguments = arguments, HostData = hostData };

		return await stateMachineScopeManager.Start(stateMachineClass, securityContext ?? SecurityContext.Restricted).ConfigureAwait(false);
	}

	public async ValueTask<DataModelValue> ExecuteStateMachine(Uri location,
															   DataModelValue arguments = default,
															   SessionId? sessionId = null,
															   SecurityContext? securityContext = null,
															   DataModelValue hostData = default)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new LocationStateMachine(location) { SessionId = sessionId!, Arguments = arguments, HostData = hostData };

		return await stateMachineScopeManager.Execute(stateMachineClass, securityContext ?? SecurityContext.Restricted).ConfigureAwait(false);
	}

	public async ValueTask<StateMachineResult> StartStateMachine(Uri location,
																 DataModelValue arguments = default,
																 SessionId? sessionId = null,
																 SecurityContext? securityContext = null,
																 DataModelValue hostData = default)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new LocationStateMachine(location) { SessionId = sessionId!, Arguments = arguments, HostData = hostData };

		return await stateMachineScopeManager.Start(stateMachineClass, securityContext ?? SecurityContext.Restricted).ConfigureAwait(false);
	}

	public async ValueTask<DataModelValue> ExecuteStateMachine(string scxml,
															   DataModelValue arguments = default,
															   SessionId? sessionId = null,
															   Uri? location = null,
															   SecurityContext? securityContext = null,
															   DataModelValue hostData = default)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new ScxmlStringStateMachine(scxml) { SessionId = sessionId!, Location = location!, Arguments = arguments, HostData = hostData };

		return await stateMachineScopeManager.Execute(stateMachineClass, securityContext ?? SecurityContext.Restricted).ConfigureAwait(false);
	}

	public async ValueTask<StateMachineResult> StartStateMachine(string scxml,
																 DataModelValue arguments = default,
																 SessionId? sessionId = null,
																 Uri? location = null,
																 SecurityContext? securityContext = null,
																 DataModelValue hostData = default)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		var stateMachineClass = new ScxmlStringStateMachine(scxml) { SessionId = sessionId!, Location = location!, Arguments = arguments, HostData = hostData };

		return await stateMachineScopeManager.Start(stateMachineClass, securityContext ?? SecurityContext.Restricted).ConfigureAwait(false);
	}

	public async ValueTask DestroyStateMachine(SessionId sessionId)
	{
		var stateMachineScopeManager = await GetStateMachineScopeManager().ConfigureAwait(false);

		await stateMachineScopeManager.Destroy(sessionId).ConfigureAwait(false);
	}
}
