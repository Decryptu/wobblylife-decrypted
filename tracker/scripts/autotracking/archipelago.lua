ScriptHost:LoadScript("scripts/autotracking/item_mapping.lua")

CUR_INDEX = -1

function onClear(slot_data)
    CUR_INDEX = -1
    for _, v in pairs(ITEM_MAPPING) do
        local obj = Tracker:FindObjectForCode(v[1])
        if obj then
            obj.Active = false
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

Archipelago:AddClearHandler("wobbly_clear", onClear)
Archipelago:AddItemHandler("wobbly_item", onItem)
