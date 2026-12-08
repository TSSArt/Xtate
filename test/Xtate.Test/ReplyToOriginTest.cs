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
using Xtate.Security;
using Xtate.StateMachine;

namespace Xtate.Test;

/// <summary>
///     W3C SCXML 5.10.1: <c>_event.origin</c> with <c>_event.origintype</c> lets the receiver send a response back to the
///     sender.
/// </summary>
[TestClass]
public class ReplyToOriginTest
{
	private static readonly SecurityContext SessionsContext = SecurityContext.Create(SecurityPermissions.RunIoBoundTasks | SecurityPermissions.SendEventsToSessions);

	[TestMethod]
	[Ignore("ScxmlIoProcessor.GetTargetServiceId refuses the origin it gives itself: the origin of a session is " +
			"'ioprocessor:///#_scxml_<id>' (CreateStateMachineTarget), but IsTargetSessionId only takes a target that starts " +
			"with '#_scxml_', so the reply of the responder fails (invalid target format) and the requester never gets it.")]
	public async Task Reply_ToTheOriginOfAnEvent_ReachesTheSender()
	{
		await using var application = await XtateApplication.CreateBuilder().Start();

		var responder = await application.StartStateMachine(
							"""
							<scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="waiting">
							  <state id="waiting">
							    <transition event="request" target="done">
							      <send event="response" typeexpr="_event.origintype" targetexpr="_event.origin" />
							    </transition>
							  </state>
							  <final id="done" />
							</scxml>
							""", sessionId: SessionId.FromString("responder"), securityContext: SessionsContext);

		var requester = await application.ExecuteStateMachine(
							"""
							<scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="asking">
							  <state id="asking">
							    <onentry><send event="request" target="#_scxml_responder" /></onentry>
							    <transition event="response" target="answered" />
							    <transition event="error" target="failed" />
							  </state>
							  <final id="answered"><donedata><content expr="'answered'" /></donedata></final>
							  <final id="failed"><donedata><content expr="'failed'" /></donedata></final>
							</scxml>
							""", sessionId: SessionId.FromString("requester"), securityContext: SessionsContext);

		Assert.AreEqual(expected: "answered", requester.AsString());

		await responder.GetResult();
	}
}
