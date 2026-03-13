// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

// dllmain.cpp : Defines the entry point for the MonitorArranger module interface DLL.
//
// This file follows the PowerToys module interface pattern (see PowerOCR, ColorPicker, etc.)
// and is designed to be compiled within the PowerToys source tree.

#include "pch.h"

#include <interface/powertoy_module_interface.h>
#include "trace.h"
#include "Generated Files/resource.h"
#include <common/logger/logger.h>
#include <common/SettingsAPI/settings_objects.h>
#include <common/utils/resources.h>

#include <MonitorArranger/MonitorArrangerModuleInterface/MonitorArrangerConstants.h>
#include <common/interop/shared_constants.h>
#include <common/utils/logger_helper.h>
#include <common/utils/winapi_error.h>

BOOL APIENTRY DllMain(HMODULE /*hModule*/,
                      DWORD ul_reason_for_call,
                      LPVOID /*lpReserved*/)
{
    switch (ul_reason_for_call)
    {
    case DLL_PROCESS_ATTACH:
        Trace::RegisterProvider();
        break;
    case DLL_THREAD_ATTACH:
        break;
    case DLL_THREAD_DETACH:
        break;
    case DLL_PROCESS_DETACH:
        Trace::UnregisterProvider();
        break;
    }

    return TRUE;
}

namespace
{
    const wchar_t JSON_KEY_PROPERTIES[] = L"properties";
    const wchar_t JSON_KEY_WIN[] = L"win";
    const wchar_t JSON_KEY_ALT[] = L"alt";
    const wchar_t JSON_KEY_CTRL[] = L"ctrl";
    const wchar_t JSON_KEY_SHIFT[] = L"shift";
    const wchar_t JSON_KEY_CODE[] = L"code";
    const wchar_t JSON_KEY_ACTIVATION_SHORTCUT[] = L"ActivationShortcut";
}

struct ModuleSettings
{
} g_settings;

// Shared event names for inter-process communication
namespace MonitorArrangerSharedConstants
{
    const wchar_t SHOW_MONITOR_ARRANGER_EVENT[] = L"PowerToys_MonitorArranger_ShowEvent";
    const wchar_t TERMINATE_MONITOR_ARRANGER_EVENT[] = L"PowerToys_MonitorArranger_TerminateEvent";
}

class MonitorArranger : public PowertoyModuleIface
{
private:
    bool m_enabled = false;

    std::wstring app_name;
    std::wstring app_key;

    HANDLE m_hProcess = nullptr;

    static const int MAX_WAIT_MILLISEC = 10000;

    Hotkey m_hotkey;

    // Handle to event used to invoke MonitorArranger
    HANDLE m_hInvokeEvent;
    // Handle to event used to terminate MonitorArranger
    HANDLE m_hTerminateEvent;

    void parse_hotkey(PowerToysSettings::PowerToyValues& settings)
    {
        auto settingsObject = settings.get_raw_json();
        if (settingsObject.GetView().Size())
        {
            try
            {
                auto jsonHotkeyObject = settingsObject.GetNamedObject(JSON_KEY_PROPERTIES).GetNamedObject(JSON_KEY_ACTIVATION_SHORTCUT);
                m_hotkey.win = jsonHotkeyObject.GetNamedBoolean(JSON_KEY_WIN);
                m_hotkey.alt = jsonHotkeyObject.GetNamedBoolean(JSON_KEY_ALT);
                m_hotkey.shift = jsonHotkeyObject.GetNamedBoolean(JSON_KEY_SHIFT);
                m_hotkey.ctrl = jsonHotkeyObject.GetNamedBoolean(JSON_KEY_CTRL);
                m_hotkey.key = static_cast<unsigned char>(jsonHotkeyObject.GetNamedNumber(JSON_KEY_CODE));
            }
            catch (...)
            {
                Logger::error("Failed to initialize MonitorArranger start shortcut");
            }
        }
        else
        {
            Logger::info("MonitorArranger settings are empty");
        }

        if (!m_hotkey.key)
        {
            Logger::info("MonitorArranger is going to use default shortcut");
            m_hotkey.win = true;
            m_hotkey.alt = true;
            m_hotkey.shift = false;
            m_hotkey.ctrl = false;
            m_hotkey.key = 'P';
        }
    }

    bool is_process_running()
    {
        return m_hProcess && WaitForSingleObject(m_hProcess, 0) == WAIT_TIMEOUT;
    }

    void launch_process()
    {
        Logger::trace(L"Starting MonitorArranger process");
        unsigned long powertoys_pid = GetCurrentProcessId();

        std::wstring executable_args = L"";
        executable_args.append(std::to_wstring(powertoys_pid));

        SHELLEXECUTEINFOW sei{ sizeof(sei) };
        sei.fMask = { SEE_MASK_NOCLOSEPROCESS | SEE_MASK_FLAG_NO_UI };
        sei.lpFile = L"PowerToys.MonitorArranger.exe";
        sei.nShow = SW_SHOWNORMAL;
        sei.lpParameters = executable_args.data();
        if (ShellExecuteExW(&sei))
        {
            Logger::trace("Successfully started the MonitorArranger process");
        }
        else
        {
            Logger::error(L"MonitorArranger failed to start. {}", get_last_error_or_default(GetLastError()));
        }

        m_hProcess = sei.hProcess;
    }

    void init_settings()
    {
        try
        {
            PowerToysSettings::PowerToyValues settings =
                PowerToysSettings::PowerToyValues::load_from_settings_file(get_key());

            parse_hotkey(settings);
        }
        catch (std::exception&)
        {
            Logger::warn(L"An exception occurred while loading the settings file");
        }
    }

public:
    MonitorArranger()
    {
        app_name = GET_RESOURCE_STRING(IDS_MONITORARRANGER_NAME);
        app_key = MonitorArrangerConstants::ModuleKey;
        LoggerHelpers::init_logger(app_key, L"ModuleInterface", "MonitorArranger");
        m_hInvokeEvent = CreateDefaultEvent(MonitorArrangerSharedConstants::SHOW_MONITOR_ARRANGER_EVENT);
        m_hTerminateEvent = CreateDefaultEvent(MonitorArrangerSharedConstants::TERMINATE_MONITOR_ARRANGER_EVENT);
        init_settings();
    }

    ~MonitorArranger()
    {
        if (m_enabled)
        {
        }
        m_enabled = false;
    }

    virtual void destroy() override
    {
        Logger::trace("MonitorArranger::destroy()");
        delete this;
    }

    virtual const wchar_t* get_name() override
    {
        return app_name.c_str();
    }

    virtual const wchar_t* get_key() override
    {
        return app_key.c_str();
    }

    virtual powertoys_gpo::gpo_rule_configured_t gpo_policy_enabled_configuration() override
    {
        return powertoys_gpo::getConfiguredMonitorArrangerEnabledValue();
    }

    virtual bool get_config(wchar_t* buffer, int* buffer_size) override
    {
        HINSTANCE hinstance = reinterpret_cast<HINSTANCE>(&__ImageBase);

        PowerToysSettings::Settings settings(hinstance, get_name());
        settings.set_description(GET_RESOURCE_STRING(IDS_MONITORARRANGER_SETTINGS_DESC));
        settings.set_overview_link(L"https://aka.ms/PowerToysOverview_MonitorArranger");

        return settings.serialize_to_buffer(buffer, buffer_size);
    }

    virtual void call_custom_action(const wchar_t* /*action*/) override
    {
    }

    virtual void set_config(const wchar_t* config) override
    {
        try
        {
            PowerToysSettings::PowerToyValues values =
                PowerToysSettings::PowerToyValues::from_json_string(config, get_key());

            parse_hotkey(values);
            values.save_to_settings_file();
        }
        catch (std::exception&)
        {
            // Improper JSON.
        }
    }

    virtual void enable()
    {
        Logger::trace("MonitorArranger::enable()");
        ResetEvent(m_hInvokeEvent);
        launch_process();
        m_enabled = true;
        Trace::EnableMonitorArranger(true);
    };

    virtual void disable()
    {
        Logger::trace("MonitorArranger::disable()");
        if (m_enabled)
        {
            ResetEvent(m_hInvokeEvent);
            SetEvent(m_hTerminateEvent);
            if (m_hProcess)
            {
                WaitForSingleObject(m_hProcess, 1500);
                TerminateProcess(m_hProcess, 1);
            }
        }

        m_enabled = false;
        Trace::EnableMonitorArranger(false);
    }

    virtual bool on_hotkey(size_t /*hotkeyId*/) override
    {
        if (m_enabled)
        {
            Logger::trace(L"MonitorArranger hotkey pressed");
            if (!is_process_running())
            {
                launch_process();
            }

            SetEvent(m_hInvokeEvent);
            return true;
        }

        return false;
    }

    virtual size_t get_hotkeys(Hotkey* hotkeys, size_t buffer_size) override
    {
        if (m_hotkey.key)
        {
            if (hotkeys && buffer_size >= 1)
            {
                hotkeys[0] = m_hotkey;
            }

            return 1;
        }
        else
        {
            return 0;
        }
    }

    virtual bool is_enabled() override
    {
        return m_enabled;
    }

    virtual bool is_enabled_by_default() const override
    {
        return false;
    }
};

extern "C" __declspec(dllexport) PowertoyModuleIface* __cdecl powertoy_create()
{
    return new MonitorArranger();
}
