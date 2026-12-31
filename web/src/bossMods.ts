// The Boss mods page's entry point (boss-mods.html, #509)
import "./site";
import { setUpBossMods } from "./bossMods/page";

const root = document.getElementById("boss-mods");
if (root) void setUpBossMods(root);
