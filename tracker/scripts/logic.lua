function has(code)
    return Tracker:ProviderCountForCode(code) > 0
end

function has_aerial()
    return has("jetpack") or has("propeller_hat") or has("parachute")
        or has("cloud_pack") or has("helicopter") or has("plane")
end

function has_underground()
    return has("headlamp") or has("jetpack") or has("propeller_hat")
end

function has_real_estate()
    return has_aerial() or has("speedboat")
end

function has_space()
    return has("space_license")
end

function has_deep_space()
    return has("space_license") and has("spaceship")
        and (has("robot_flight") or has("alien_gravity"))
end
