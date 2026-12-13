-- ForeverTranslate: Bridge.lua
-- Real-time one-way visual bridge (Addon -> ForeverTranslate.exe), protocol v2.
-- Sends incoming chat messages instantly (<100ms, zero WoWChatLog.txt flush delay).

local _, NS = ...

local Bridge = {}
NS.Bridge = Bridge

Bridge.PROTOCOL_VERSION = 2
Bridge.COLS = 64
Bridge.ROWS = 8
Bridge.CELL_PX = 3
Bridge.CAPACITY = (Bridge.COLS * Bridge.ROWS) / 2 -- 256 bytes
Bridge.HEADER_SIZE = 11
Bridge.MAX_PAYLOAD = Bridge.CAPACITY - Bridge.HEADER_SIZE -- 245 bytes
Bridge.MAX_PARTS = 255
Bridge.HOLD_SECONDS = 0.12
Bridge.HOLD_FRAMES = 3
Bridge.MAX_QUEUE_HI = 60 -- whisper / party / raid / guild / instance
Bridge.MAX_QUEUE_LO = 18 -- say / yell / public channels (dropped first when busy)
Bridge.MAX_TEXT = 420
Bridge.TYPE = { CHAT_IN = 1, TRANSLATE_OUT = 2, HELLO = 3, TEST = 4 }

local LEVELS = { [0] = 0, [1] = 85, [2] = 170, [3] = 255 }
local seqCounter = 0
local msgCounter = 0

function Bridge.Checksum(bytes, first, last)
    local sum1, sum2 = 0, 0
    for i = first, last do
        sum1 = (sum1 + bytes[i]) % 255
        sum2 = (sum2 + sum1) % 255
    end
    return sum1, sum2
end

function Bridge.BuildPackets(pktType, text)
    text = text or ""
    local maxBytes = Bridge.MAX_PAYLOAD * Bridge.MAX_PARTS
    if #text > maxBytes then text = text:sub(1, maxBytes) end
    local total = math.max(1, math.ceil(#text / Bridge.MAX_PAYLOAD))
    msgCounter = (msgCounter % 255) + 1

    local packets = {}
    for part = 0, total - 1 do
        local chunk = text:sub(part * Bridge.MAX_PAYLOAD + 1, (part + 1) * Bridge.MAX_PAYLOAD)
        seqCounter = (seqCounter % 255) + 1
        local pkt = { 0xA5, 0x5A, Bridge.PROTOCOL_VERSION, seqCounter, pktType, msgCounter, part, total, #chunk, 0, 0 }
        for i = 1, #chunk do
            pkt[Bridge.HEADER_SIZE + i] = chunk:byte(i)
        end
        local body = {}
        for i = 3, 9 do body[#body + 1] = pkt[i] end
        for i = Bridge.HEADER_SIZE + 1, #pkt do body[#body + 1] = pkt[i] end
        local s1, s2 = Bridge.Checksum(body, 1, #body)
        pkt[10] = s1
        pkt[11] = s2
        packets[#packets + 1] = pkt
    end
    return packets
end

function Bridge.CellColor(nibble, cellIndex)
    local r = LEVELS[math.floor(nibble / 4) % 4]
    local g = LEVELS[nibble % 4]
    local b = (cellIndex % 2 == 0) and 255 or 0
    return r, g, b
end

function Bridge.PacketToCellColors(pkt)
    local colors = {}
    local totalCells = Bridge.COLS * Bridge.ROWS
    local cell = 0
    for i = 1, #pkt do
        local byte = pkt[i]
        local hi = math.floor(byte / 16)
        local lo = byte % 16
        local r, g, b = Bridge.CellColor(hi, cell)
        colors[#colors + 1] = r; colors[#colors + 1] = g; colors[#colors + 1] = b
        cell = cell + 1
        r, g, b = Bridge.CellColor(lo, cell)
        colors[#colors + 1] = r; colors[#colors + 1] = g; colors[#colors + 1] = b
        cell = cell + 1
    end
    while cell < totalCells do
        colors[#colors + 1] = 0; colors[#colors + 1] = 0; colors[#colors + 1] = 0
        cell = cell + 1
    end
    return colors
end

local frame, driver
local textures = {}
local queueHi, queueLo = {}, {}
local current, holdLeft, holdFrames = nil, 0, 0

local function UpdateScale()
    if not frame or not GetPhysicalScreenSize then return end
    local _, physHeight = GetPhysicalScreenSize()
    if not physHeight or physHeight <= 0 then return end
    local pixelScale = 768 / physHeight
    if frame.SetIgnoreParentScale then
        frame:SetIgnoreParentScale(true)
        frame:SetScale(pixelScale)
    else
        frame:SetScale(pixelScale / UIParent:GetEffectiveScale())
    end
end

local function Render(pkt)
    local colors = Bridge.PacketToCellColors(pkt)
    for i = 1, #textures do
        local o = (i - 1) * 3
        textures[i]:SetColorTexture(colors[o + 1] / 255, colors[o + 2] / 255, colors[o + 3] / 255, 1)
    end
end

local function Pump(_, elapsed)
    if current then
        holdLeft = holdLeft - (elapsed or 0)
        holdFrames = holdFrames - 1
        if holdLeft > 0 or holdFrames > 0 then return end
        current = nil
    end
    local nextPkt = table.remove(queueHi, 1) or table.remove(queueLo, 1)
    if nextPkt then
        Render(nextPkt.bytes)
        current = nextPkt
        holdLeft = Bridge.HOLD_SECONDS
        holdFrames = Bridge.HOLD_FRAMES
        frame:Show()
    elseif frame:IsShown() then
        frame:Hide()
    end
end

function Bridge:Init()
    if frame then return end
    local size = Bridge.CELL_PX
    frame = CreateFrame("Frame", "ForeverTranslateZBridgeFrame", UIParent)
    frame:SetFrameStrata("TOOLTIP")
    frame:SetFrameLevel(9000)
    frame:EnableMouse(false)
    frame:SetPoint("TOPLEFT", UIParent, "TOPLEFT", 0, 0)
    frame:SetSize(Bridge.COLS * size, Bridge.ROWS * size)

    for row = 0, Bridge.ROWS - 1 do
        for col = 0, Bridge.COLS - 1 do
            local tex = frame:CreateTexture(nil, "OVERLAY")
            tex:SetSize(size, size)
            tex:SetPoint("TOPLEFT", frame, "TOPLEFT", col * size, -(row * size))
            tex:SetColorTexture(0, 0, 0, 1)
            textures[#textures + 1] = tex
        end
    end

    UpdateScale()
    frame:Hide()

    driver = CreateFrame("Frame", nil, UIParent)
    driver:SetScript("OnUpdate", Pump)
    pcall(driver.RegisterEvent, driver, "DISPLAY_SIZE_CHANGED")
    pcall(driver.RegisterEvent, driver, "UI_SCALE_CHANGED")
    driver:SetScript("OnEvent", UpdateScale)
end

function Bridge:Send(pktType, text, lowPriority)
    if not frame then return false end
    local packets = Bridge.BuildPackets(pktType, text)
    local q = lowPriority and queueLo or queueHi
    local limit = lowPriority and Bridge.MAX_QUEUE_LO or Bridge.MAX_QUEUE_HI
    -- Never queue a partial multi-part message: drop whole oldest messages instead
    if #q + #packets > limit then
        if lowPriority then return false end
        while #q > 0 and #q + #packets > limit do table.remove(q, 1) end
    end
    for i = 1, #packets do
        q[#q + 1] = { bytes = packets[i], type = pktType }
    end
    return true
end

-- Real-time passive chat listener -> sends immediately to ForeverTranslate.exe
local EVENT_TO_TAG = {
    CHAT_MSG_SAY                 = "SAY",
    CHAT_MSG_YELL                = "YELL",
    CHAT_MSG_PARTY               = "PARTY",
    CHAT_MSG_PARTY_LEADER        = "PARTY",
    CHAT_MSG_RAID                = "RAID",
    CHAT_MSG_RAID_LEADER         = "RAID",
    CHAT_MSG_RAID_WARNING        = "RAID",
    CHAT_MSG_INSTANCE_CHAT       = "INSTANCE",
    CHAT_MSG_INSTANCE_CHAT_LEADER= "INSTANCE",
    CHAT_MSG_GUILD               = "GUILD",
    CHAT_MSG_OFFICER             = "GUILD",
    CHAT_MSG_WHISPER             = "WHISPER",
    CHAT_MSG_BN_WHISPER          = "WHISPER",
    CHAT_MSG_CHANNEL             = "CHANNEL",
}

local LOW_PRIORITY = { SAY = true, YELL = true, TRADE = true, GENERAL = true, LFG = true, OTHER = true }

-- Messages auto-generated by other addons (quest trackers, map pins, boss mods...)
local ADDON_PREFIXES = {
    "^%[APR%]", "^Questie", "^%[Questie", "^%[DBM", "^DBM", "^%[BigWigs", "^%[RCLC", "^%[Details",
    "^%[WIM", "^%[Auctionator", "^%[GQF", "^%[QGZ", "^%[QuestGoToZ", "^%[FTZ", "Map Pin Location",
    "^%[[A-Z][A-Z0-9]?[A-Z0-9]?[A-Z0-9]?[A-Z0-9]?%]%s",
}

local function IsSecret(v)
    return type(issecretvalue) == "function" and issecretvalue(v) or false
end

local function CleanText(msg)
    if type(msg) ~= "string" then return "" end
    local s = msg:gsub("|c%x%x%x%x%x%x%x%x|H.-|h(.-)|h|r", "%1")
    s = s:gsub("|H.-|h(.-)|h", "%1")
    s = s:gsub("|c%x%x%x%x%x%x%x%x", "")
    s = s:gsub("|r", "")
    s = s:gsub("|T.-|t", "")
    s = s:gsub("|A.-|a", "")
    s = s:gsub("|K.-|k", "")
    s = s:gsub("{[^}]*}", "")
    s = s:gsub("|", "/")
    s = s:gsub("[\r\n\t]+", " ")
    s = s:gsub("%s%s+", " ")
    s = s:match("^%s*(.-)%s*$") or s
    if #s > Bridge.MAX_TEXT then s = s:sub(1, Bridge.MAX_TEXT) end
    return s
end

local function IsAddonSpam(s)
    for i = 1, #ADDON_PREFIXES do
        if s:find(ADDON_PREFIXES[i]) then return true end
    end
    return false
end

local playerName
local recent = {}
local recentCount = 0

local function OnChatEvent(event, msg, sender, channelBaseName)
    if not frame or IsSecret(msg) or IsSecret(sender) then return end
    if type(msg) ~= "string" or msg == "" then return end
    local ch = EVENT_TO_TAG[event]
    if not ch then return end

    local shortSender = (type(sender) == "string" and (sender:match("^([^%-]+)") or sender)) or "?"
    playerName = playerName or (UnitName and UnitName("player"))
    if playerName and shortSender == playerName then return end -- never echo our own messages

    if ch == "CHANNEL" then
        local low = (type(channelBaseName) == "string" and channelBaseName or ""):lower()
        if low:find("trade", 1, true) then ch = "TRADE"
        elseif low:find("general", 1, true) then ch = "GENERAL"
        elseif low:find("lookingforgroup", 1, true) or low:find("lfg", 1, true) then ch = "LFG"
        else ch = "OTHER" end
    end

    local clean = CleanText(msg)
    if clean == "" or not clean:find("%a") or IsAddonSpam(clean) then return end

    -- Drop identical spam from the same sender within 20 seconds
    local key = shortSender .. "\1" .. clean
    local now = GetTime and GetTime() or 0
    if recent[key] and (now - recent[key]) < 20 then return end
    recent[key] = now
    recentCount = recentCount + 1
    if recentCount > 300 then recent = {}; recentCount = 0 end

    Bridge:Send(Bridge.TYPE.CHAT_IN, ch .. "|" .. shortSender .. "|" .. clean, LOW_PRIORITY[ch])
end

local errorShown = false
local listener = CreateFrame("Frame")
for ev in pairs(EVENT_TO_TAG) do pcall(listener.RegisterEvent, listener, ev) end
listener:SetScript("OnEvent", function(_, event, msg, sender, _, _, _, _, _, _, channelBaseName)
    local ok, err = pcall(OnChatEvent, event, msg, sender, channelBaseName)
    if not ok and not errorShown then
        errorShown = true
        if NS.Print then NS:Print("Kopru hatasi: " .. tostring(err)) end
    end
end)

function Bridge:SendTest()
    if not frame then
        NS:Print("|cffff4444Kopru baslatilamadi.|r /reload deneyin.")
        return
    end
    Bridge:Send(Bridge.TYPE.TEST, "FTZ test " .. date("%H:%M:%S"))
    NS:Print("Test paketi gonderildi. ForeverTranslateZ penceresinde 'Kopru testi OK' gorunmeli.")
end

NS:RegisterCallback("PLAYER_LOGIN", function()
    local ok, err = pcall(Bridge.Init, Bridge)
    if not ok then
        NS:Print("|cffff4444Kopru baslatma hatasi:|r " .. tostring(err))
        return
    end
    Bridge:Send(Bridge.TYPE.HELLO, "FTZ/" .. (NS.VERSION or "2.1.0"))
end)
