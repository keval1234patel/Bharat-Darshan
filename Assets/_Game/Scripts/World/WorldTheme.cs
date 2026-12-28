using UnityEngine;

namespace InfiniteRoad.World
{
    // WorldTheme is a data asset that holds every material used to build the world and the runner.
    // Keeping them in one place means the look of the game can be changed (new textures, a night
    // version, a desert version, ...) without touching any code.
    // The editor tool "Bharat Darshan > Build Game" creates and fills this asset automatically.
    [CreateAssetMenu(fileName = "WorldTheme", menuName = "Bharat Darshan/World Theme")]
    public class WorldTheme : ScriptableObject
    {
        // ---------- Highway ----------
        [Header("Highway")]
        public Material asphalt;          // the road surface
        public Material lanePaint;        // white lane markings (also the white lime paint on tree trunks)
        public Material roadPatch;        // darker repaired asphalt patches
        public Material shoulder;         // red-brown soil (murram) beside the road

        // ---------- Countryside ----------
        [Header("Countryside")]
        public Material grassVerge;       // dry scrubby grass between the shoulder and the fields
        public Material fieldGreen;       // green crop rows
        public Material fieldDry;         // golden, ripe or harvested crop rows
        public Material fieldPloughed;    // bare ploughed earth
        public Material bark;             // tree trunks
        public Material leavesDark;       // dark green tree crowns (neem, mango)
        public Material leavesLight;      // lighter, sunlit tree crowns
        public Material leafCards;        // see-through sprays of leaves on the outside of tree crowns (alpha cut-out, both sides)
        public Material trunkPaintRed;    // the red band painted on roadside tree trunks

        // ---------- Indian buildings ----------
        [Header("Indian buildings")]
        public Material[] houseWalls;     // plastered walls painted in bright colours (pink, turquoise, yellow ...)
        public Material rawBrick;         // bare red brick of houses still being built
        public Material shutter;          // rolling steel shop shutters
        public Material shopOpen;         // open shop fronts with shelves of colourful goods
        public Material[] shopSigns;      // painted shop sign boards in different colours
        public Material trim;             // concrete sunshades (chajja), floor bands and parapet caps
        public Material roof;             // flat concrete roof tops
        public Material waterTank;        // black plastic water tanks on the roofs
        public Material corrugatedSheet;  // tin roofs of dhabas and shop canopies
        public Material saffronFlag;      // saffron flags on poles
        public Material rope;             // woven rope of charpai cots outside dhabas

        // ---------- Road signs ----------
        [Header("Road signs")]
        public Material signGreen;        // green face of town and distance boards
        public Material signBrown;        // brown face of tourist boards (famous places)
        public Material signText;         // white lettering on the boards (Curved Text shader)

        // ---------- Roadside ----------
        [Header("Roadside")]
        public Material darkMetal;        // metal parts, wires, frames
        public Material wood;             // wooden frames, cargo floors

        // ---------- Obstacles ----------
        [Header("Obstacles")]
        public Material concrete;         // concrete road barriers and electricity poles
        public Material plasticRed;       // plastic water-filled barriers (red)
        public Material plasticWhite;     // plastic water-filled barriers (white)
        public Material stripesRedWhite;  // red/white striped boards
        public Material hazardStripes;    // yellow/black warning stripes
        public Material galvanized;       // scaffolding poles, wheel hubs, cross-arms
        public Material bamboo;           // bamboo poles of the festival banner arch
        public Material bannerCloth;      // printed cloth of the festival banner arch
        public Material reflector;        // small orange reflectors / warning lamps
        public Material glass;            // vehicle and house windows
        public Material rubber;           // tyres and seats
        public Material tailLight;        // glowing red rear lights

        // ---------- Indian vehicles ----------
        [Header("Indian vehicles")]
        public Material vehiclePaint;     // white base paint; each vehicle gets its own colour on top
        public Material autoCanopy;       // the yellow roof of auto-rickshaws (and tempo tailgates)
        public Material tarpaulin;        // blue plastic sheet over tempo loads
        public Material numberPlate;      // yellow commercial number plates

        // ---------- Sudden obstacles ----------
        [Header("Sudden obstacles")]
        public Material headlight;        // bright white van headlights (flash as a warning)
        public Material warningRed;       // glowing red target markers and lamps
        public Material warningAmber;     // flashing amber warning lamps

        // ---------- Coins and everyday details ----------
        [Header("Coins and details")]
        public Material coinGold;         // shiny gold coins to collect
        public Material grime;            // dark, dusty plaster at the bottom of walls (where rain splashes mud)
        public Material riderShirt;       // the shirt of the man riding the motorbike
        public Material water;            // river water under bridges
        public Material sand;             // desert sand (Rajasthan) and dunes
        public Material rock;             // granite boulders (the Deccan)
        public Material mustard;          // yellow mustard fields (north Indian plains)
        public Material landmarkStone;    // carved stone of famous monuments (white; each monument tints it)
        public Material animalFur;        // matte white coat of the roadside animals (each animal tints it)

        // ---------- Runner ----------
        [Header("Runner character")]
        public Material skin;             // skin
        public Material shirt;            // running vest
        public Material shorts;           // running shorts
        public Material shoe;             // shoe upper
        public Material sole;             // shoe sole
        public Material hair;             // hair
        public Material sock;             // socks
    }
}
