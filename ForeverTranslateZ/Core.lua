-- ForeverTranslate: Core.lua
-- Minimal, taint-safe CurseForge-style addon core.
-- Automatically enables WoW's built-in /chatlog (LoggingChat(1)) so
-- ForeverTranslate.exe can display live Turkish chat translations.

local addonName, NS = ...

NS.ADDON_NAME = addonName
NS.VERSION = "2.3.4"
NS.PREFIX = "|cff00d4ff[FTZ]|r "

NS.DEFAULTS = {
    showChatTrLink = true,
    autoChatLog = true,
}

function NS:IsSafeString(v)
    return type(v) == "string"
end

function NS:Print(msg)
    if DEFAULT_CHAT_FRAME then
        DEFAULT_CHAT_FRAME:AddMessage(self.PREFIX .. tostring(msg))
    end
end

local callbacks = {}

function NS:RegisterCallback(eventName, fn)
    if not callbacks[eventName] then
        callbacks[eventName] = {}
    end
    table.insert(callbacks[eventName], fn)
end

local function FireCallbacks(eventName, ...)
    local list = callbacks[eventName]
    if not list then return end
    for i = 1, #list do
        pcall(list[i], ...)
    end
end

local function MergeDefaults(target, defaults)
    if type(target) ~= "table" then target = {} end
    for k, v in pairs(defaults) do
        if target[k] == nil then
            target[k] = v
        end
    end
    return target
end

local function EnsureChatLogging()
    if NS.db and NS.db.autoChatLog and type(LoggingChat) == "function" then
        if not LoggingChat() then
            LoggingChat(1)
        end
    end
end

local frame = CreateFrame("Frame")
frame:RegisterEvent("ADDON_LOADED")
frame:RegisterEvent("PLAYER_LOGIN")
frame:SetScript("OnEvent", function(_, event, arg1)
    if event == "ADDON_LOADED" and arg1 == addonName then
        ForeverTranslateZDB = MergeDefaults(ForeverTranslateZDB, NS.DEFAULTS)
        NS.db = ForeverTranslateZDB
    elseif event == "PLAYER_LOGIN" then
        EnsureChatLogging()
        FireCallbacks("PLAYER_LOGIN")

        SLASH_FOREVERTRANSLATEZ1 = "/ftr"
        SLASH_FOREVERTRANSLATEZ2 = "/forevertranslatez"
        SlashCmdList["FOREVERTRANSLATEZ"] = function(raw)
            local cmd = (raw or ""):match("^%s*(%S*)"):lower()
            if cmd == "toggle" or cmd == "link" then
                NS.db.showChatTrLink = not NS.db.showChatTrLink
                NS:Print("[TR] chat linki: " .. (NS.db.showChatTrLink and "|cff00ff00ACIK|r" or "|cffff4444KAPALI|r"))
            elseif cmd == "chatlog" then
                NS.db.autoChatLog = not NS.db.autoChatLog
                if type(LoggingChat) == "function" then
                    LoggingChat(NS.db.autoChatLog and 1 or 0)
                end
                NS:Print("Otomatik /chatlog: " .. (NS.db.autoChatLog and "|cff00ff00ACIK|r" or "|cffff4444KAPALI|r"))
            elseif cmd == "test" then
                if NS.Bridge and NS.Bridge.SendTest then NS.Bridge:SendTest() end
            elseif cmd == "diag" or cmd == "kontrol" then
                local v, build, _, toc = GetBuildInfo()
                local pw, ph = 0, 0
                if type(GetPhysicalScreenSize) == "function" then pw, ph = GetPhysicalScreenSize() end
                local bf = _G["ForeverTranslateZBridgeFrame"]
                local logOn = (type(LoggingChat) == "function" and LoggingChat()) and true or false
                NS:Print("=== Sistem Kontrolu (v" .. NS.VERSION .. ") ===")
                NS:Print("1. Istemci: " .. tostring(v) .. " (" .. tostring(build) .. ", TOC " .. tostring(toc) .. ") Ekran: " .. tostring(pw) .. "x" .. tostring(ph))
                NS:Print("2. Canli Kopru Frame: " .. (bf and "|cff00ff00HAZIR|r" or "|cffff4444YOK (/reload atin)|r"))
                NS:Print("3. Otomatik /chatlog: " .. (logOn and "|cff00ff00AKTIF|r" or "|cffffaa00KAPALI|r") .. " | [TR] Linki: " .. ((NS.db and NS.db.showChatTrLink) and "|cff00ff00AKTIF|r" or "|cffffaa00KAPALI|r"))
                if NS.Bridge and NS.Bridge.SendTest then NS.Bridge:SendTest() end
            elseif cmd == "version" then
                local v, _, _, toc = GetBuildInfo()
                NS:Print(string.format("ForeverTranslateZ v%s (Istemci %s / TOC %s)", NS.VERSION, tostring(v), tostring(toc)))
            else
                NS:Print("v" .. NS.VERSION .. " — /ftr kontrol (tanilama) | /ftr test | /ftr toggle | /ftr chatlog")
            end
        end

        NS:Print("v" .. NS.VERSION .. " yuklendi. Chatte [TR] -> Alt+R | Yazarken Alt+T (veya Ctrl+T) | Yardim: /ftr")
    end
end)
