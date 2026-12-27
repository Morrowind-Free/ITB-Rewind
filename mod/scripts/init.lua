-- Entry point of the ITB Mod Loader. Rewind does its work outside the game: this file only
-- writes a few log lines and reports the version, and never touches the run.

local source = debug.getinfo(1, "S").source or ""
if source:sub(1, 1) == "@" then source = source:sub(2) end
source = source:gsub("\\", "/")
local scriptsDir = source:match("^(.*)/[^/]+$") or "."
local modRoot = scriptsDir:match("^(.*)/scripts$") or scriptsDir

-- The window and the command line use the same folders; REWIND_DATA_DIR wins when it is set.
local function dataRoot()
	local env = os.getenv
	if env("REWIND_DATA_DIR") and env("REWIND_DATA_DIR") ~= "" then
		return env("REWIND_DATA_DIR")
	end
	if package.config:sub(1, 1) == "\\" then
		local base = env("LOCALAPPDATA") or env("USERPROFILE") or "."
		return base .. "\\ITB-Rewind"
	end
	local home = env("HOME") or "."
	local mac = io.open(home .. "/Library/Application Support", "r")
	if mac then
		mac:close()
		return home .. "/Library/Application Support/ITB-Rewind"
	end
	local xdg = env("XDG_DATA_HOME")
	if xdg and xdg ~= "" then
		return xdg .. "/ITB-Rewind"
	end
	return home .. "/.local/share/ITB-Rewind"
end

local root = dataRoot()

local logger
do
	local ok, chunk = pcall(dofile, modRoot .. "/game/log.lua")
	if ok and type(chunk) == "table" and type(chunk.write) == "function" then
		logger = chunk
	end
end

-- One message per line: English first, then the same line in Chinese, so log.txt reads the
-- same for both audiences.
local function note(level, message)
	if type(LOG) == "function" then pcall(LOG, "Rewind " .. message) end
	if logger then pcall(logger.write, root, level, "lua", message) end
end

local function readVersion()
	local file = io.open(modRoot .. "/VERSION", "rb")
	if not file then return "unknown" end
	local text = file:read("*a") or ""
	file:close()
	text = text:gsub("^%s+", ""):gsub("%s+$", "")
	if text == "" then return "unknown" end
	return text
end

local version = readVersion()

local function init(self)
	note("INFO", "init, version " .. version .. " (初始化，版本 " .. version .. ")")
end

local function load(self)
	note("INFO", "loaded, version " .. version .. " (已加载，版本 " .. version .. ")")
end

return {
	id = "rewind",
	name = "Rewind",
	version = version,
	modApiVersion = "2.3.0",
	gameVersion = "1.2.93",
	requirements = {},
	dependencies = {},
	init = init,
	load = load,
}
