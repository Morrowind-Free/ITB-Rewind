-- Appends to log.txt in the data folder. The window, the scripts and the game share one line
-- format: time, level, source, one sentence. A stack trace goes on the lines below, indented by
-- two spaces. The same sentence twice in a row is written once.

local MAX_BYTES = 512 * 1024
local KEEP_BYTES = 256 * 1024

local lastKey = nil

local function slash(path)
	return (tostring(path):gsub("\\", "/"))
end

local function withSlash(path)
	path = slash(path)
	if path:sub(-1) ~= "/" then path = path .. "/" end
	return path
end

local function ensureDir(dir)
	local probe = io.open(withSlash(dir) .. ".keep", "a")
	if probe then
		probe:close()
		return
	end
	if package.config:sub(1, 1) == "\\" then
		local win = slash(dir):gsub("/", "\\"):gsub("\\+$", "")
		os.execute('cmd /c mkdir "' .. win .. '" >nul 2>nul')
	else
		local posix = slash(dir):gsub('"', "")
		os.execute('mkdir -p "' .. posix .. '" 2>/dev/null')
	end
end

local function trim(path)
	local file = io.open(path, "rb")
	if file == nil then return end
	local size = file:seek("end") or 0
	if size <= MAX_BYTES then
		file:close()
		return
	end
	file:seek("set", size - KEEP_BYTES)
	local tail = file:read("*a") or ""
	file:close()
	local cut = string.find(tail, "\n", 1, true)
	if cut then tail = string.sub(tail, cut + 1) end
	local out = io.open(path, "wb")
	if out == nil then return end
	out:write(tail)
	out:close()
end

local function write(dir, level, source, message)
	if type(dir) ~= "string" or dir == "" then return false end
	message = tostring(message or "")
	message = string.gsub(message, "\r\n", "\n")
	message = string.gsub(message, "\r", "\n")
	message = string.gsub(message, "^%s+", ""):gsub("%s+$", "")
	if message == "" then return false end
	local key = tostring(level) .. "\0" .. tostring(source) .. "\0" .. message
	if key == lastKey then return true end
	lastKey = key
	dir = withSlash(dir)
	ensureDir(dir)
	local path = dir .. "log.txt"
	local head, rest = string.match(message, "^([^\n]*)\n(.*)$")
	if head == nil then head = message end
	local line = string.format(
		"%s %-5s %-8s %s\n",
		os.date("%Y-%m-%d %H:%M:%S"),
		tostring(level or "INFO"),
		tostring(source or "lua"),
		head
	)
	if rest ~= nil and rest ~= "" then
		line = line .. "  " .. string.gsub(rest, "\n", "\n  ")
		if string.sub(line, -1) ~= "\n" then line = line .. "\n" end
	end
	trim(path)
	local file = nil
	for _ = 1, 4 do
		file = io.open(path, "a")
		if file then break end
	end
	if file == nil then
		lastKey = nil
		return false
	end
	file:write(line)
	file:close()
	return true
end

return { write = write }
