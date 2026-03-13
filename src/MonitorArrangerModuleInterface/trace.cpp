// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#include "pch.h"
#include "trace.h"

// {A1B2C3D4-E5F6-7890-ABCD-MONITORARRANG}
TRACELOGGING_DEFINE_PROVIDER(
    g_hProvider,
    "Microsoft.PowerToys.MonitorArranger",
    (0xa1b2c3d4, 0xe5f6, 0x7890, 0xab, 0xcd, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01),
    TraceLoggingOptionProjectTelemetry());

void Trace::RegisterProvider() noexcept
{
    TraceLoggingRegister(g_hProvider);
}

void Trace::UnregisterProvider() noexcept
{
    TraceLoggingUnregister(g_hProvider);
}

void Trace::EnableMonitorArranger(const bool enabled) noexcept
{
    TraceLoggingWrite(
        g_hProvider,
        "MonitorArranger_EnableMonitorArranger",
        ProjectTelemetryPrivacyDataTag(ProjectTelemetryTag_ProductAndServicePerformance),
        TraceLoggingKeyword(PROJECT_KEYWORD_MEASURE),
        TraceLoggingBoolean(enabled, "Enabled"));
}
