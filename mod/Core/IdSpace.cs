namespace WobblyLifeDecrypted.Core
{
    /// <summary>
    /// Mirrors BASE_ID and item IDs from apworld/wobbly_life/items.py.
    /// </summary>
    public static class IdSpace
    {
        public const long BaseId = 1_211_020_000L;

        // World access
        public const long SpaceLicense = BaseId + 1;

        // Traversal outfits (ClothingCustom)
        public const long Jetpack = BaseId + 10;
        public const long PropellerHat = BaseId + 11;
        public const long Parachute = BaseId + 12;
        public const long MoonBoots = BaseId + 13;
        public const long CloudPack = BaseId + 14;
        public const long Headlamp = BaseId + 15;
        public const long WizardMagicCape = BaseId + 16;
        public const long AncientTrialHat = BaseId + 17;
        public const long WeatherDataHat = BaseId + 18;
        public const long RobotFlightSuit = BaseId + 20;
        public const long AlienGravitySuit = BaseId + 21;
        public const long MiningDrillSuit = BaseId + 22;

        // Vehicle licenses
        public const long HelicopterLicense = BaseId + 30;
        public const long PlaneLicense = BaseId + 31;
        public const long SpeedboatLicense = BaseId + 32;
        public const long UfoLicense = BaseId + 33;
        public const long SpaceshipLicense = BaseId + 34;
        public const long AsteroidRoverLicense = BaseId + 35;

        // House deeds
        public const long DeedCozyApartment = BaseId + 100;
        public const long DeedMountainCabin = BaseId + 101;
        public const long DeedBeachHouse = BaseId + 102;
        public const long DeedIslandMansion = BaseId + 103;
        public const long DeedSpaceHotelSuite = BaseId + 104;
        public const long DeedSpaceMansion = BaseId + 105;

        // Pets
        public const long PetGhost = BaseId + 120;
        public const long PetFrog = BaseId + 121;
        public const long PetDino = BaseId + 122;
        public const long PetBee = BaseId + 123;
        public const long PetNinja = BaseId + 124;
        public const long PetToxicWasteMonster = BaseId + 125;
        public const long PetRobotButler = BaseId + 126;
        public const long PetCopterBot = BaseId + 127;
        public const long PetVoidCrystal = BaseId + 128;

        // Currency
        public const long Cash500 = BaseId + 150;
        public const long Cash1000 = BaseId + 151;
        public const long SpaceCredits500 = BaseId + 152;
        public const long Cash100 = BaseId + 300;
        public const long Cash250 = BaseId + 301;
        public const long RandomOutfitPiece = BaseId + 302;
        public const long RandomVehicleUnlock = BaseId + 303;
        public const long SpaceCredits200 = BaseId + 304;

        // Traps
        public const long TrapRagdoll = BaseId + 400;
        public const long TrapTinyWobbly = BaseId + 401;
        public const long TrapGravityFlip = BaseId + 402;
        public const long TrapTaxAudit = BaseId + 403;
    }
}
