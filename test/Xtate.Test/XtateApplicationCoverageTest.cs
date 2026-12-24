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
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Xtate.Class;
using Xtate.DataTypes;
using Xtate.IoC;
using Xtate.IoC.Options;
using Xtate.Persistence;
using Xtate.Scxml;
using Xtate.Security;
using Xtate.StateMachine;
using Xtate.StateMachineHost;
using Xtate.StateMachineHost.Services;
using FluentStateMachineBuilder = Xtate.StateMachineFluentBuilder.StateMachineFluentBuilder;

namespace Xtate.Test;

[TestClass]
public class XtateApplicationCoverageTest
{
	[TestMethod]
	public async Task BuilderAddsServicesAppliesOptionsAndCreatesFluentBuilder()
	{
		var servicesAdded = false;
		var builder = XtateApplication.CreateBuilder();

		Assert.AreSame(builder, builder.AddServices(_ => servicesAdded = true));
		Assert.AreSame(builder, builder.Configure<XtateApplicationOptions>(options => options.PersistenceLevel = PersistenceLevel.None));
		await using var application = await builder.Start();

		Assert.IsTrue(servicesAdded);
		Assert.IsNotNull(application.CreateStateMachineBuilder());
		await application.Stop();
	}

	[TestMethod]
	public void ApplicationOptionsRemainMutableForPostConstructionConfiguration()
	{
		var options = new XtateApplicationOptions { PersistenceLevel = PersistenceLevel.StableState };

		Assert.AreEqual(PersistenceLevel.StableState, options.PersistenceLevel);

		options.PersistenceLevel = PersistenceLevel.Transition;

		Assert.AreEqual(PersistenceLevel.Transition, options.PersistenceLevel);
	}

	[TestMethod]
	public void OptionsProviderForwardsTheIdleTimeoutAndTheXIncludeLimit()
	{
		var options = new XtateApplicationOptions { DestroyOnIdleTimeout = TimeSpan.FromMinutes(3), XIncludeMaxNestingLevel = 23 };
		var provider = new XtateApplicationOptionsProvider(Mock.Of<IOptions<XtateApplicationOptions>>(source => source.Value == options));

		Assert.AreEqual(TimeSpan.FromMinutes(3), ((IDestroyOnIdleTimeout)provider).IdleTimeout);
		Assert.AreEqual(expected: 23, ((IXIncludeOptions)provider).MaxNestingLevel);
	}

	[TestMethod]
	public async Task StaticStartCreatesAnApplicationThatSupportsSynchronousDisposal()
	{
		var application = await XtateApplication.Start();

		await application.Stop();
		await application.DisposeAsync();
	}

	[TestMethod]
	[DataRow(PersistenceLevel.None)]
	[DataRow(PersistenceLevel.StableState)]
	public async Task StopRequestOfAnIoProcessorHostReachesTheProgram(PersistenceLevel persistenceLevel)
	{
		StopRequest? stopRequest = null;
		await using var application = await XtateApplication.CreateBuilder()
															.AddServices(services => services.AddShared<IIoProcessorHost>(
																			 SharedWithin.Container,
																			 async sp =>
																			 {
																				 stopRequest = await sp.GetRequiredService<StopRequest>();

																				 return Mock.Of<IIoProcessorHost>();
																			 }))
															.Configure<XtateApplicationOptions>(options => options.PersistenceLevel = persistenceLevel)
															.Start();

		var waiting = application.WaitForStopRequest();
		Assert.IsFalse(waiting.IsCompleted);

		stopRequest!.Raise();
		await waiting;

		await application.WaitForStopRequest();
	}

	[TestMethod]
	public async Task ApplicationForwardsRuntimeAndLocationRequestsToScopeManager()
	{
		var manager = new Mock<IStateMachineScopeManager>();
		manager.Setup(item => item.Execute(It.IsAny<StateMachineClass>(), SecurityContext.Restricted))
			   .ReturnsAsync(new DataModelValue("executed"));
		manager.Setup(item => item.Start(It.IsAny<StateMachineClass>(), SecurityContext.Restricted))
			   .ReturnsAsync(new StateMachineResult(Task.FromResult(new DataModelValue("started"))));
		manager.Setup(item => item.Destroy(It.IsAny<SessionId>())).Returns(default(ValueTask));
		var fluentBuilder = new FluentStateMachineBuilder
							{
								Builder = null!,
								StateFluentBuilderFactory = null!,
								ParallelFluentBuilderFactory = null!,
								FinalFluentBuilderFactory = null!
							};
		var services = new ServiceCollection();
		services.AddConstant(manager.Object);
		services.AddConstant(fluentBuilder);
		var provider = services.BuildProvider();
		await using var application = new XtateApplication(provider);
		var stateMachine = new StateMachineEntity();
		var location = new Uri("https://example.test/machine.scxml");
		var sessionId = SessionId.FromString("coverage-session");

		Assert.AreEqual(expected: "executed", (await application.ExecuteStateMachine(stateMachine, arguments: 1, sessionId, location)).AsString());
		Assert.AreEqual(expected: "started", (await (await application.StartStateMachine(stateMachine, arguments: 2, sessionId, location)).GetResult()).AsString());
		Assert.AreEqual(expected: "executed", (await application.ExecuteStateMachine(location, arguments: 3, sessionId)).AsString());
		Assert.AreEqual(expected: "started", (await (await application.StartStateMachine(location, arguments: 4, sessionId)).GetResult()).AsString());
		Assert.AreSame(fluentBuilder, application.CreateStateMachineBuilder());
		await application.DestroyStateMachine(sessionId);

		manager.Verify(item => item.Execute(It.Is<RuntimeStateMachine>(machine => machine.SessionId == sessionId), SecurityContext.Restricted), Times.Once);
		manager.Verify(item => item.Start(It.Is<RuntimeStateMachine>(machine => machine.SessionId == sessionId), SecurityContext.Restricted), Times.Once);
		manager.Verify(item => item.Execute(It.Is<LocationStateMachine>(machine => machine.SessionId == sessionId), SecurityContext.Restricted), Times.Once);
		manager.Verify(item => item.Start(It.Is<LocationStateMachine>(machine => machine.SessionId == sessionId), SecurityContext.Restricted), Times.Once);
		manager.Verify(item => item.Destroy(sessionId), Times.Once);
	}

	[TestMethod]
	public async Task InitializeStartsHostAndStopForwardsToIt()
	{
		var host = new Mock<IStateMachineHost>();
		host.Setup(item => item.Start()).Returns(default(ValueTask));
		host.Setup(item => item.Stop()).Returns(default(ValueTask));
		var services = new ServiceCollection();
		services.AddConstant(host.Object);
		await using var application = new XtateApplication(services.BuildProvider());

		await application.InitializeAsync();
		await application.Stop();

		host.Verify(item => item.Start(), Times.Once);
		host.Verify(item => item.Stop(), Times.Once);
	}
}
