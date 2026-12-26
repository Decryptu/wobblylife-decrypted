ScriptHost:LoadScript("scripts/autotracking/item_mapping.lua")
ScriptHost:LoadScript("scripts/autotracking/location_mapping.lua")

CUR_INDEX = -1

function onClear(slot_data)
    CUR_INDEX = -1
    for _, v in pairs(ITEM_MAPPING) do
        local obj = Tracker:FindObjectForCode(v[1])
        if obj then
            obj.Active = false
        end
    end
    for _, loc_path in pairs(LOCATION_MAPPING) do
        local obj = Tracker:FindObjectForCode(loc_path)
        if obj then
            obj.AvailableChestCount = obj.ChestCount
        end
    end
end

function onItem(index, item_id, item_name, player_number)
    if index <= CUR_INDEX then
        return
    end
    CUR_INDEX = index
    local v = ITEM_MAPPING[item_id]
    if not v then
        return
    end
    local obj = Tracker:FindObjectForCode(v[1])
    if obj then
        obj.Active = true
    end
end

function onLocation(location_id, location_name)
    local loc_path = LOCATION_MAPPING[location_id]
    if not loc_path then
        return
    end
    local obj = Tracker:FindObjectForCode(loc_path)
    if obj then
        obj.AvailableChestCount = math.max(0, obj.AvailableChestCount - 1)
    end
end

Archipelago:AddClearHandler("wobbly_clear", onClear)
Archipelago:AddItemHandler("wobbly_item", onItem)
Archipelago:AddLocationHandler("wobbly_location", onLocation)
