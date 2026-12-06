-- Aseprite 自定义层级分组工具：不创建原生图层组，配置保存在母版 dlr/layer-groups 扩展属性中。
local CONFIG_VERSION = 1
local PICKER_PAGE_SIZE = 16
local PROPERTY_KEY = "dlr/layer-groups"

local configDirectory = app.params["config_dir"] or app.fs.joinPath(app.fs.userConfigPath, "layer-group-manager")
local configPath = app.fs.joinPath(configDirectory, "groups.json")

local store = { version = CONFIG_VERSION, documents = {} }
local sprite = nil
local currentDocument = nil
local groups = {}
local targetFrame = 1
local layerEntries = {}
local layersByKey = {}
local mainDialog = nil
local picker = nil
local statusMessage = ""
local groupSerial = 0
local visibilityControls = {}
local selectionButtons = {}
local markedLayerId = nil

local buildMainDialog
local buildLayerPicker

local function trim(text)
  return (tostring(text or ""):gsub("^%s+", ""):gsub("%s+$", ""))
end

local function setStatus(text)
  statusMessage = tostring(text or "")
  if mainDialog then
    mainDialog:modify{ id = "status", text = statusMessage }
  end
end

local function guard(callback)
  local ok, err = pcall(callback)
  if not ok then
    setStatus(err)
    app.alert{ title = "层级分组工具", text = tostring(err) }
  end
end

local function decodeDocument(savedDocument)
  local document = {
    target_frame = tonumber(savedDocument.target_frame) or 1,
    groups = {}
  }
  for _, savedGroup in ipairs(savedDocument.groups or {}) do
    local group = {
      id = tostring(savedGroup.id or ""),
      name = tostring(savedGroup.name or "未命名组"),
      expanded = savedGroup.expanded == true,
      layerKeys = {}
    }
    for _, key in ipairs(savedGroup.layer_keys or {}) do
      group.layerKeys[#group.layerKeys + 1] = tostring(key)
    end
    if group.id ~= "" then document.groups[#document.groups + 1] = group end
  end
  return document
end

local function encodeDocument(document)
  local savedGroups = {}
  for _, group in ipairs(document.groups) do
    savedGroups[#savedGroups + 1] = {
      id = group.id,
      name = group.name,
      expanded = group.expanded,
      layer_keys = group.layerKeys
    }
  end
  return {
    version = CONFIG_VERSION,
    target_frame = document.target_frame,
    groups = savedGroups
  }
end

local function loadLegacyStore()
  store = { version = CONFIG_VERSION, documents = {} }
  if not app.fs.isFile(configPath) then return end

  local file, openError = io.open(configPath, "rb")
  if not file then error("无法读取旧版本地分组：" .. tostring(openError)) end
  local content = file:read("*a")
  file:close()

  local ok, decoded = pcall(json.decode, content)
  if not ok then error("旧版本地分组不是有效 JSON：" .. configPath .. "\n" .. tostring(decoded)) end
  if tonumber(decoded.version or 1) > CONFIG_VERSION then error("旧版本地分组来自更新版本的工具，未读取，避免覆盖数据。") end

  for _, savedDocument in ipairs(decoded.documents or {}) do
    if type(savedDocument.key) == "string" and savedDocument.key ~= "" then
      local document = decodeDocument(savedDocument)
      document.key = savedDocument.key
      store.documents[#store.documents + 1] = document
    end
  end
end

local function readMasterDocument()
  local encoded = sprite.properties(PROPERTY_KEY).config
  if encoded == nil or encoded == "" then return nil end
  if type(encoded) ~= "string" then error("母版中的分组属性格式不正确。") end
  local ok, decoded = pcall(json.decode, encoded)
  if not ok then error("母版中的分组属性不是有效 JSON：" .. tostring(decoded)) end
  if tonumber(decoded.version or 1) > CONFIG_VERSION then error("母版分组来自更新版本的工具，当前脚本未读取，避免覆盖数据。") end
  return decodeDocument(decoded)
end

local function writeMasterDocument()
  if not currentDocument then return false, "尚未绑定母版。" end
  currentDocument.target_frame = targetFrame
  local encodeOk, encoded = pcall(json.encode, encodeDocument(currentDocument))
  if not encodeOk then return false, "无法编码母版分组：" .. tostring(encoded) end
  local setOk, setError = pcall(function() sprite.properties(PROPERTY_KEY).config = encoded end)
  if not setOk then return false, "无法写入母版扩展属性：" .. tostring(setError) end
  return true
end

local function persist()
  local ok, err = writeMasterDocument()
  if not ok then setStatus("操作已执行，但母版属性写入失败：" .. tostring(err)) end
  return ok
end

local function documentKey(targetSprite)
  local filename = targetSprite.filename
  if not filename or filename == "" or not app.fs.isFile(filename) then return nil end
  return "file:" .. filename:gsub("\\", "/"):lower()
end

local function findLegacyDocument(key)
  for _, document in ipairs(store.documents) do
    if document.key == key then return document end
  end
  return nil
end

local function clampFrame(value)
  local count = sprite and #sprite.frames or 1
  local number = tonumber(value) or 1
  if number ~= number then number = 1 end
  number = math.floor(number)
  return math.max(1, math.min(count, number))
end

local function rebuildLayerIndex()
  layerEntries = {}
  layersByKey = {}

  local pathOccurrences = {}

  local function walk(layers, prefix, prefixKey)
    for index = #layers, 1, -1 do
      local layer = layers[index]
      local path = prefix == "" and layer.name or prefix .. " / " .. layer.name
      local segmentKey = #layer.name .. ":" .. layer.name
      local pathKey = prefixKey == "" and segmentKey or prefixKey .. "|" .. segmentKey
      local occurrence = (pathOccurrences[pathKey] or 0) + 1
      pathOccurrences[pathKey] = occurrence
      local key = "path:" .. pathKey .. "#" .. occurrence

      local entry = {
        key = key,
        layer = layer,
        name = layer.name,
        path = path,
        label = (layer.isGroup and "[原生组] " or "") .. path,
        index = #layerEntries + 1
      }
      layerEntries[#layerEntries + 1] = entry
      layersByKey[key] = entry
      if layer.isGroup then walk(layer.layers, path, pathKey) end
    end
  end

  walk(sprite.layers, "", "")
end

local function findGroup(groupId)
  for _, group in ipairs(groups) do
    if group.id == groupId then return group end
  end
  return nil
end

local function newGroupId()
  local candidate
  repeat
    groupSerial = groupSerial + 1
    candidate = tostring(os.time()) .. "-" .. tostring(groupSerial)
  until not findGroup(candidate)
  return candidate
end

local function validGroupLayers(group)
  local result = {}
  for _, key in ipairs(group.layerKeys) do
    local entry = layersByKey[key]
    if entry then result[#result + 1] = entry end
  end
  return result
end

local function setLayerVisible(layer, visible)
  layer.isVisible = visible
  if visible then
    local parent = layer.parent
    while parent and parent ~= sprite do
      parent.isVisible = true
      parent = parent.parent
    end
  end
end

local function isLayerActuallyVisible(layer)
  local current = layer
  while current and current ~= sprite do
    if not current.isVisible then return false end
    current = current.parent
  end
  return true
end

local function groupVisibilityState(group)
  local members = validGroupLayers(group)
  if #members == 0 then return "empty" end
  local visibleCount = 0
  for _, entry in ipairs(members) do
    if isLayerActuallyVisible(entry.layer) then visibleCount = visibleCount + 1 end
  end
  if visibleCount == #members then return "all" end
  if visibleCount == 0 then return "none" end
  return "partial"
end

local function groupVisibilityText(group)
  local state = groupVisibilityState(group)
  if state == "all" then return "● 全部可见" end
  if state == "none" then return "○ 全部隐藏" end
  if state == "partial" then return "◆ 部分可见" end
  return "○ 空组"
end

local function layerVisibilityText(key)
  local entry = layersByKey[key]
  if not entry then return "? 图层丢失" end
  return isLayerActuallyVisible(entry.layer) and "● 显示中" or "○ 已隐藏"
end

local function activeLayerId()
  local layer = app.layer
  return layer and layer.id
end

local function selectionText(selected)
  return selected and "✓ 已选中" or "选中"
end

local function refreshSelectionControls()
  if not mainDialog then return end
  local nextId = activeLayerId()
  if nextId == markedLayerId then return end
  for _, id in ipairs(selectionButtons[markedLayerId] or {}) do
    mainDialog:modify{ id = id, text = selectionText(false) }
  end
  for _, id in ipairs(selectionButtons[nextId] or {}) do
    mainDialog:modify{ id = id, text = selectionText(true) }
  end
  markedLayerId = nextId
end

local function refreshVisibilityControls()
  if not mainDialog then return end
  for _, control in ipairs(visibilityControls) do
    local text
    if control.kind == "group" then
      local group = findGroup(control.groupId)
      if group then text = groupVisibilityText(group) end
    else
      text = layerVisibilityText(control.key)
    end
    if text then mainDialog:modify{ id = control.id, text = text } end
  end
end

local function applyGroupVisibility(groupId, visible)
  local group = assert(findGroup(groupId), "自定义组已不存在，请刷新。")
  rebuildLayerIndex()
  local count = 0
  for _, key in ipairs(group.layerKeys) do
    local entry = layersByKey[key]
    if entry then
      setLayerVisible(entry.layer, visible)
      count = count + 1
    end
  end
  app.refresh()
  setStatus("已" .. (visible and "显示" or "隐藏") .. "「" .. group.name .. "」中的 " .. count .. " 个图层。")
  refreshVisibilityControls()
end

local function applySingleVisibility(key, visible)
  rebuildLayerIndex()
  local entry = assert(layersByKey[key], "图层已不存在，请刷新。")
  setLayerVisible(entry.layer, visible)
  app.refresh()
  setStatus("已" .. (visible and "显示" or "隐藏") .. "图层：" .. entry.path)
  refreshVisibilityControls()
end

local function toggleGroupVisibility(groupId)
  local group = assert(findGroup(groupId), "自定义组已不存在，请刷新。")
  rebuildLayerIndex()
  applyGroupVisibility(groupId, groupVisibilityState(group) ~= "all")
end

local function toggleSingleVisibility(key)
  rebuildLayerIndex()
  local entry = assert(layersByKey[key], "图层已不存在，请刷新。")
  applySingleVisibility(key, not isLayerActuallyVisible(entry.layer))
end

local function selectLayer(key)
  rebuildLayerIndex()
  local entry = assert(layersByKey[key], "图层已不存在，请刷新。")
  targetFrame = clampFrame(targetFrame)
  app.activeSprite = sprite
  app.frame = targetFrame

  local parent = entry.layer.parent
  while parent and parent ~= sprite do
    if parent.isGroup then parent.isExpanded = true end
    parent = parent.parent
  end

  local selected = false
  pcall(function()
    app.layer = entry.layer
    selected = app.layer == entry.layer
  end)
  if not selected then app.activeLayer = entry.layer end
  assert(app.layer == entry.layer, "Aseprite 未能切换活动图层：" .. entry.path)

  refreshSelectionControls()
  app.refresh()
  persist()
  setStatus("已选中第 " .. targetFrame .. " 帧 / " .. entry.path)
end

local function bindActiveSprite()
  local activeSprite = app.sprite
  if not activeSprite then
    app.alert("请先打开一个 Aseprite 文件。")
    return false
  end
  local key = documentKey(activeSprite)
  if not key then
    app.alert("请先保存当前文件，再使用分组工具。")
    return false
  end

  local activeFrameNumber = app.frame and app.frame.frameNumber or 1
  sprite = activeSprite
  local masterDocument = readMasterDocument()
  local legacyDocument = masterDocument == nil and findLegacyDocument(key) or nil
  currentDocument = masterDocument or legacyDocument or { target_frame = activeFrameNumber, groups = {} }
  groups = currentDocument.groups
  targetFrame = clampFrame(currentDocument.target_frame or activeFrameNumber)
  rebuildLayerIndex()

  if legacyDocument then
    if persist() then
      statusMessage = "已将旧版本地分组写入母版；请按 Ctrl+S 保存母版。"
    end
  elseif masterDocument then
    statusMessage = "已读取母版中的分组。"
  else
    statusMessage = "新分组将保存在母版中；修改后请按 Ctrl+S。"
  end
  return true
end

local function closePicker()
  if picker and picker.dialog then
    local dialog = picker.dialog
    picker.dialog = nil
    dialog:close()
  end
  picker = nil
end

local function createGroup()
  local name = trim(mainDialog.data.newGroupName)
  if name == "" then name = "新建组 " .. tostring(#groups + 1) end
  groups[#groups + 1] = {
    id = newGroupId(),
    name = name,
    expanded = true,
    layerKeys = {}
  }
  persist()
  statusMessage = "已新建自定义组「" .. name .. "」。"
  buildMainDialog()
end

local function reorderGroup(fromIndex)
  local group = groups[fromIndex]
  local positions = {}
  for index, neighbor in ipairs(groups) do
    local placement = "当前位置"
    if index < fromIndex then
      placement = "在「" .. neighbor.name .. "」前"
    elseif index > fromIndex then
      placement = "在「" .. neighbor.name .. "」后"
    end
    positions[index] = "第 " .. index .. " 位（" .. placement .. "）"
  end

  local dlg = Dialog{ title = "调整组顺序", parent = mainDialog }
  dlg:label{ text = "移动「" .. group.name .. "」" }
  dlg:newrow()
  dlg:combobox{ id = "position", label = "移至", options = positions, option = positions[fromIndex] }
  dlg:newrow()
  dlg:button{ id = "confirm", text = "移动" }
  dlg:button{ id = "cancel", text = "取消" }
  dlg:show()

  local choice = dlg.data
  if not choice.confirm or choice.position == positions[fromIndex] then return end
  for toIndex, position in ipairs(positions) do
    if position == choice.position then
      table.remove(groups, fromIndex)
      table.insert(groups, toIndex, group)
      if persist() then
        statusMessage = "已将「" .. group.name .. "」移到第 " .. toIndex .. " 位。"
      end
      buildMainDialog(true)
      return
    end
  end
end

local function deleteGroup(groupId)
  local group = assert(findGroup(groupId), "自定义组已不存在。")
  local choice = app.alert{
    title = "删除自定义组",
    text = "删除「" .. group.name .. "」？\n只删除自定义分组，不删除 Aseprite 图层。",
    buttons = { "删除", "取消" }
  }
  if choice ~= 1 then return end
  for index, item in ipairs(groups) do
    if item.id == groupId then
      table.remove(groups, index)
      break
    end
  end
  persist()
  statusMessage = "已删除自定义组「" .. group.name .. "」。"
  buildMainDialog()
end

local function syncPickerSelection()
  if not picker or not picker.dialog then return end
  for _, row in ipairs(picker.rows) do
    picker.selected[row.key] = picker.dialog.data[row.id] and true or nil
  end
end

local function confirmPicker()
  syncPickerSelection()
  local group = findGroup(picker.groupId)
  if not group then
    closePicker()
    error("自定义组已被删除，未应用图层选择。")
  end

  local keys = {}
  for _, entry in ipairs(picker.allEntries) do
    if picker.selected[entry.key] then keys[#keys + 1] = entry.key end
  end
  group.layerKeys = keys
  group.expanded = true
  persist()
  closePicker()
  statusMessage = "已更新「" .. group.name .. "」的图层，共 " .. #keys .. " 层。"
  buildMainDialog()
end

buildLayerPicker = function()
  local oldBounds = nil
  if picker.dialog then
    oldBounds = picker.dialog.bounds
    local oldDialog = picker.dialog
    picker.dialog = nil
    oldDialog:close()
  end

  local group = findGroup(picker.groupId)
  if not group then closePicker() return end
  local filtered = {}
  local filter = string.lower(picker.filter)
  for _, entry in ipairs(picker.allEntries) do
    if filter == "" or string.find(string.lower(entry.path), filter, 1, true) then
      filtered[#filtered + 1] = entry
    end
  end

  local pageCount = math.max(1, math.ceil(#filtered / PICKER_PAGE_SIZE))
  picker.page = math.max(1, math.min(pageCount, picker.page))
  local first = (picker.page - 1) * PICKER_PAGE_SIZE + 1
  local last = math.min(#filtered, first + PICKER_PAGE_SIZE - 1)
  picker.rows = {}

  local dlg
  dlg = Dialog{
    title = "编辑图层 - " .. group.name,
    onclose = function()
      if picker and picker.dialog == dlg then picker = nil end
    end
  }
  picker.dialog = dlg

  dlg:entry{ id = "filter", label = "筛选", text = picker.filter }
  dlg:button{ text = "应用", onclick = function()
    guard(function()
      syncPickerSelection()
      picker.filter = trim(dlg.data.filter)
      picker.page = 1
      buildLayerPicker()
    end)
  end }
  dlg:button{ text = "清空", onclick = function()
    guard(function()
      syncPickerSelection()
      picker.filter = ""
      picker.page = 1
      buildLayerPicker()
    end)
  end }
  dlg:newrow()
  dlg:label{ text = "第 " .. picker.page .. "/" .. pageCount .. " 页，共 " .. #filtered .. " 层；勾选可跨页保留。" }
  dlg:newrow()

  if #filtered == 0 then
    dlg:label{ text = "没有匹配的图层。" }
    dlg:newrow()
  else
    for index = first, last do
      local entry = filtered[index]
      local widgetId = "layer_" .. entry.index
      picker.rows[#picker.rows + 1] = { id = widgetId, key = entry.key }
      dlg:check{ id = widgetId, text = entry.label, selected = picker.selected[entry.key] == true }
      dlg:newrow()
    end
  end

  dlg:button{ text = "上一页", onclick = function()
    guard(function()
      syncPickerSelection()
      picker.page = picker.page - 1
      buildLayerPicker()
    end)
  end }
  dlg:button{ text = "下一页", onclick = function()
    guard(function()
      syncPickerSelection()
      picker.page = picker.page + 1
      buildLayerPicker()
    end)
  end }
  dlg:button{ text = "全选本页", onclick = function()
    guard(function()
      syncPickerSelection()
      for _, row in ipairs(picker.rows) do picker.selected[row.key] = true end
      buildLayerPicker()
    end)
  end }
  dlg:button{ text = "清空本页", onclick = function()
    guard(function()
      syncPickerSelection()
      for _, row in ipairs(picker.rows) do picker.selected[row.key] = nil end
      buildLayerPicker()
    end)
  end }
  dlg:newrow()
  dlg:button{ text = "确定", onclick = function() guard(confirmPicker) end }
  dlg:button{ text = "取消" }

  dlg:show{ wait = false, bounds = oldBounds, autoscrollbars = true }
end

local function openLayerPicker(groupId)
  local group = assert(findGroup(groupId), "自定义组已不存在。")
  rebuildLayerIndex()
  closePicker()
  picker = {
    groupId = groupId,
    allEntries = layerEntries,
    selected = {},
    page = 1,
    filter = "",
    rows = {},
    dialog = nil
  }
  for _, key in ipairs(group.layerKeys) do picker.selected[key] = true end
  buildLayerPicker()
end

buildMainDialog = function(keepPickerOpen)
  local oldBounds = nil
  if mainDialog then
    oldBounds = mainDialog.bounds
    local oldDialog = mainDialog
    mainDialog = nil
    oldDialog:close()
  end
  if not keepPickerOpen then closePicker() end
  rebuildLayerIndex()
  visibilityControls = {}
  selectionButtons = {}
  markedLayerId = activeLayerId()

  local dlg
  local siteListener
  dlg = Dialog{
    title = "层级分组工具",
    -- 更新选中标识或状态文字时保留当前窗口高度。
    autofit = Align.LEFT,
    onclose = function()
      if siteListener then
        app.events:off(siteListener)
        siteListener = nil
      end
      if mainDialog == dlg then
        mainDialog = nil
        closePicker()
      end
    end
  }
  mainDialog = dlg

  local filename = sprite.filename:gsub("\\", "/"):match("([^/]+)$") or sprite.filename
  dlg:label{ text = "当前文件：" .. filename }:samerow()
  dlg:button{ text = "切换文件", onclick = function()
    guard(function()
      if bindActiveSprite() then buildMainDialog() end
    end)
  end }
  dlg:button{ text = "刷新状态", onclick = function() guard(buildMainDialog) end }
  dlg:newrow()

  dlg:label{ text = "目标帧（1-" .. #sprite.frames .. "）", hexpand = false }:samerow()
  dlg:number{
    id = "targetFrame",
    text = tostring(targetFrame),
    decimals = 0,
    onchange = function()
      targetFrame = clampFrame(dlg.data.targetFrame)
      persist()
    end
  }
  dlg:newrow()
  dlg:label{ text = "分组随母版保存（修改后请 Ctrl+S）；点击显隐状态可切换。" }
  dlg:newrow()

  dlg:label{ text = "新组名", hexpand = false }:samerow()
  dlg:entry{ id = "newGroupName", text = "" }:samerow()
  dlg:button{ text = "+ 新建自定义组", onclick = function() guard(createGroup) end }
  dlg:newrow()
  dlg:separator{ text = "自定义组（保存在当前母版的扩展属性中）" }
  dlg:newrow()

  if #groups == 0 then
    dlg:label{ text = "尚未新建组。新建后点击“编辑图层”添加成员。" }
    dlg:newrow()
  end

  for groupIndex, group in ipairs(groups) do
    local currentGroup = group
    local currentGroupIndex = groupIndex
    local members = validGroupLayers(currentGroup)
    local groupControlId = "group_visibility_" .. currentGroupIndex
    visibilityControls[#visibilityControls + 1] = {
      id = groupControlId,
      kind = "group",
      groupId = currentGroup.id
    }

    local foldId = "group_fold_" .. currentGroupIndex
    local memberControls = {}
    local function memberControl(options)
      options.id = options.id or (foldId .. "_member_" .. (#memberControls + 1))
      options.visible = currentGroup.expanded
      memberControls[#memberControls + 1] = options.id
      return options
    end

    -- 用非等宽行让箭头贴左，组名占用余下的空间。
    dlg:label{ visible = false }:samerow()
    dlg:button{
      id = foldId,
      text = currentGroup.expanded and "▼" or "▶",
      hexpand = false,
      onclick = function()
        guard(function()
          currentGroup.expanded = not currentGroup.expanded
          dlg:modify{ id = foldId, text = currentGroup.expanded and "▼" or "▶" }
          for _, id in ipairs(memberControls) do
            dlg:modify{ id = id, visible = currentGroup.expanded }
          end
          persist()
        end)
      end
    }:samerow()
    dlg:label{ text = currentGroup.name .. "（" .. #members .. " 层）" }:samerow()
    dlg:button{
      id = groupControlId,
      hexpand = false,
      text = groupVisibilityText(currentGroup),
      onclick = function() guard(function() toggleGroupVisibility(currentGroup.id) end) end
    }
    dlg:button{ text = "编辑图层", hexpand = false, onclick = function() guard(function() openLayerPicker(currentGroup.id) end) end }
    dlg:button{ text = "排序…", hexpand = false, enabled = #groups > 1, onclick = function()
      guard(function() reorderGroup(currentGroupIndex) end)
    end }
    dlg:button{ text = "删除组", hexpand = false, onclick = function() guard(function() deleteGroup(currentGroup.id) end) end }
    dlg:newrow()

    if #members == 0 then
      dlg:label(memberControl{ text = "　└─ 空组，点击“编辑图层”添加成员" })
      dlg:newrow()
    end

    local nameCounts = {}
    for _, entry in ipairs(members) do
      nameCounts[entry.name] = (nameCounts[entry.name] or 0) + 1
    end

    for memberIndex, entry in ipairs(members) do
      local key = entry.key
      local currentMemberIndex = memberIndex
      local displayName = nameCounts[entry.name] > 1 and entry.path or entry.name
      if entry.layer.isGroup then displayName = "[原生组] " .. displayName end
      local branch = currentMemberIndex == #members and "　└─ " or "　├─ "
      local layerControlId = "layer_visibility_" .. currentGroupIndex .. "_" .. currentMemberIndex
      visibilityControls[#visibilityControls + 1] = {
        id = layerControlId,
        kind = "layer",
        key = key
      }

      dlg:label(memberControl{ text = branch .. displayName }):samerow()
      dlg:button(memberControl{
        id = layerControlId,
        hexpand = false,
        text = layerVisibilityText(key),
        onclick = function() guard(function() toggleSingleVisibility(key) end) end
      })
      local layerId = entry.layer.id
      local selectId = "layer_select_" .. currentGroupIndex .. "_" .. currentMemberIndex
      selectionButtons[layerId] = selectionButtons[layerId] or {}
      table.insert(selectionButtons[layerId], selectId)
      dlg:button(memberControl{
        id = selectId,
        hexpand = false,
        text = selectionText(layerId == markedLayerId),
        onclick = function() guard(function() selectLayer(key) end) end
      })
      dlg:button(memberControl{ text = "移出", hexpand = false, onclick = function()
        guard(function()
          for index, memberKey in ipairs(currentGroup.layerKeys) do
            if memberKey == key then
              table.remove(currentGroup.layerKeys, index)
              break
            end
          end
          persist()
          buildMainDialog()
        end)
      end })
      dlg:newrow()
    end
  end

  dlg:separator{ text = "操作状态" }
  dlg:newrow()
  dlg:label{ id = "status", text = statusMessage ~= "" and statusMessage or "就绪。" }
  dlg:newrow()
  dlg:button{ text = "关闭工具" }
  siteListener = app.events:on("sitechange", refreshSelectionControls)

  dlg:show{ wait = false, bounds = oldBounds, autoscrollbars = true }
end

local function runSelfTest()
  assert(app.fs.makeAllDirectories(configDirectory), "Self-test: create temp directory")
  sprite = Sprite(4, 4, ColorMode.RGB)
  sprite.data = "Existing sprite notes"
  sprite.layers[1].name = "Body"
  local equipment = sprite:newLayer()
  equipment.name = "Equipment"
  sprite:newEmptyFrame(2)
  sprite:newEmptyFrame(3)
  app.activeSprite = sprite

  rebuildLayerIndex()
  assert(#layerEntries == 2, "Self-test: expected two layers")
  assert(layerEntries[1].key:sub(1, 5) == "path:", "Self-test: path keys required")
  assert(layerEntries[1].key ~= layerEntries[2].key, "Self-test: path keys must differ")

  local bodyKey, equipmentKey
  for _, entry in ipairs(layerEntries) do
    if entry.name == "Body" then bodyKey = entry.key end
    if entry.name == "Equipment" then equipmentKey = entry.key end
  end

  currentDocument = { key = "self-test", target_frame = 3, groups = {} }
  store = { version = CONFIG_VERSION, documents = { currentDocument } }
  groups = currentDocument.groups
  groups[1] = { id = "test", name = "测试组", expanded = true, layerKeys = { bodyKey, equipmentKey } }
  targetFrame = 3

  applyGroupVisibility("test", false)
  assert(not layersByKey[bodyKey].layer.isVisible and not layersByKey[equipmentKey].layer.isVisible, "Self-test: group hide")
  assert(groupVisibilityState(groups[1]) == "none", "Self-test: group none state")
  applyGroupVisibility("test", true)
  assert(layersByKey[bodyKey].layer.isVisible and layersByKey[equipmentKey].layer.isVisible, "Self-test: group show")
  assert(groupVisibilityState(groups[1]) == "all", "Self-test: group all state")
  applySingleVisibility(equipmentKey, false)
  assert(not layersByKey[equipmentKey].layer.isVisible, "Self-test: single hide")
  assert(groupVisibilityState(groups[1]) == "partial", "Self-test: group partial state")
  toggleSingleVisibility(equipmentKey)
  assert(layersByKey[equipmentKey].layer.isVisible, "Self-test: single toggle show")
  assert(groupVisibilityState(groups[1]) == "all", "Self-test: group all after toggle")
  toggleGroupVisibility("test")
  assert(groupVisibilityState(groups[1]) == "none", "Self-test: group toggle hide")
  toggleGroupVisibility("test")
  assert(groupVisibilityState(groups[1]) == "all", "Self-test: group toggle show")

  -- 后台模式通过按钮文本核对同层跨组的标识，以及切换前一层时的复位。
  app.layer = equipment
  markedLayerId = activeLayerId()
  selectionButtons = {
    [equipment.id] = { "equipment" },
    [layersByKey[bodyKey].layer.id] = { "body1", "body2" }
  }
  local buttonText = {}
  mainDialog = { modify = function(_, control) buttonText[control.id] = control.text end }
  selectLayer(bodyKey)
  assert(buttonText.body1 == "✓ 已选中" and buttonText.body2 == buttonText.body1, "Self-test: mark all rows of selected layer")
  assert(buttonText.equipment == "选中", "Self-test: clear previous layer selection")
  app.layer = equipment
  refreshSelectionControls()
  assert(buttonText.equipment == "✓ 已选中" and buttonText.body1 == "选中" and buttonText.body2 == "选中", "Self-test: timeline selection")
  mainDialog = nil
  selectionButtons = {}
  selectLayer(bodyKey)
  assert(app.frame.frameNumber == 3, "Self-test: target frame")
  assert(app.layer == layersByKey[bodyKey].layer, "Self-test: active layer")
  assert(type(sprite.properties(PROPERTY_KEY).config) == "string", "Self-test: master property was not written")
  assert(not app.fs.isFile(configPath), "Self-test: must not write legacy local config")
  local masterDocument = readMasterDocument()
  assert(masterDocument and #masterDocument.groups == 1, "Self-test: master document/group read")
  assert(#masterDocument.groups[1].layerKeys == 2, "Self-test: master layer membership")
  assert(masterDocument.target_frame == 3, "Self-test: master target frame")

  local testSpritePath = app.fs.joinPath(configDirectory, "self-test.aseprite")
  sprite:saveAs(testSpritePath)
  sprite:close()
  sprite = assert(app.open(testSpritePath), "Self-test: reopen sprite")
  rebuildLayerIndex()
  assert(layersByKey[bodyKey] and layersByKey[bodyKey].name == "Body", "Self-test: Body path after reopen")
  assert(layersByKey[equipmentKey] and layersByKey[equipmentKey].name == "Equipment", "Self-test: Equipment path after reopen")
  local reopenedDocument = readMasterDocument()
  assert(reopenedDocument and #reopenedDocument.groups == 1, "Self-test: master property after reopen")
  assert(#reopenedDocument.groups[1].layerKeys == 2 and reopenedDocument.target_frame == 3, "Self-test: master data after reopen")
  assert(sprite.data == "Existing sprite notes", "Self-test: existing sprite notes must be preserved")

  local passedFile = assert(io.open(app.fs.joinPath(configDirectory, "self-test.passed"), "wb"))
  passedFile:write("OK")
  passedFile:close()
  print("ASEPRITE_LAYER_GROUPS_SELF_TEST_OK")
  sprite:close()
  sprite = nil
end

if app.params["layer_groups_self_test"] == "1" then
  runSelfTest()
else
  local ok, err = pcall(function()
    loadLegacyStore()
    if bindActiveSprite() then buildMainDialog() end
  end)
  if not ok then
    app.alert{ title = "层级分组工具", text = tostring(err) }
  end
end
