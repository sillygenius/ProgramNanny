// wxWidgets ProgramNanny GUI
#include <wx/wxprec.h>
#ifndef WX_PRECOMP
#include <wx/wx.h>
#endif

#include <wx/dataview.h>
#include <wx/spinctrl.h>
#include <wx/filedlg.h>
#include <wx/dirdlg.h>
#include <wx/notebook.h>
#include <wx/statline.h>
#include <wx/filename.h>
#include <wx/stdpaths.h>
#include <wx/artprov.h>
#include <fstream>
#include <nlohmann/json.hpp>

#include "MyApp.h"
#include "WinTaskManager.h"
#include "rp_log.h"
#include "ProgramNanny.h"

using json = nlohmann::json;

// 简单的图标加载工具：优先从 wxArtProvider 获取，失败则返回空位图
static wxBitmap GetBtnBmp(wxArtID artId)
{
    wxBitmap bmp = wxArtProvider::GetBitmap(artId, wxART_BUTTON, wxSize(16, 16));
    return bmp;
}

// 版本号
const wxString APP_VERSION = wxString(PROGRAM_NANNY_VERSION);

const std::wstring PRE_DELETE_TASK_NAME_GUI = PROGRAM_NANNY_TASK_PRE_DELETE_WSTR;
const std::wstring CLEAN_UP_TASK_NAME_GUI = PROGRAM_NANNY_TASK_CLEAN_UP_WSTR;

wxIMPLEMENT_APP_NO_MAIN(MyApp);

bool MyApp::OnInit()
{
    if (!wxApp::OnInit())
        return false;
    
    MyFrame* frame = new MyFrame();
    frame->Show(true);
    return true;
}

void MyApp::StartAppWindow(int argc, char** argv)
{
    wxApp::CheckBuildOptions(WX_BUILD_OPTIONS_SIGNATURE, "program");
    wxEntryStart(argc, argv);
    wxTheApp->CallOnInit();
    wxTheApp->OnRun();
    wxTheApp->OnExit();
    wxEntryCleanup();
}

// ============================================================================
// ConfigEditDialog 实现
// ============================================================================

ConfigEditDialog::ConfigEditDialog(wxWindow* parent, ConfigEntry* entry, const std::string& rootDir)
    : wxDialog(parent, wxID_ANY, wxT("编辑配置项"), wxDefaultPosition, wxSize(500, 350))
    , m_entry(entry)
    , m_rootDir(rootDir)
{
    wxBoxSizer* mainSizer = new wxBoxSizer(wxVERTICAL);
    
    // 目录名
    wxBoxSizer* dirSizer = new wxBoxSizer(wxHORIZONTAL);
    dirSizer->Add(new wxStaticText(this, wxID_ANY, wxT("目录名称:")), 0, wxALIGN_CENTER_VERTICAL | wxRIGHT, 5);
    m_dirNameCtrl = new wxTextCtrl(this, wxID_ANY, wxString::FromUTF8(entry->dir_name), wxDefaultPosition, wxSize(300, -1));
    dirSizer->Add(m_dirNameCtrl, 1, wxEXPAND);
    wxButton* browseBtn = new wxButton(this, wxID_ANY, wxT("浏览..."));
    browseBtn->Bind(wxEVT_BUTTON, &ConfigEditDialog::OnBrowseDir, this);
    dirSizer->Add(browseBtn, 0, wxLEFT, 5);
    mainSizer->Add(dirSizer, 0, wxEXPAND | wxALL, 10);
    
    // 保留时间
    wxBoxSizer* keepSizer = new wxBoxSizer(wxHORIZONTAL);
    keepSizer->Add(new wxStaticText(this, wxID_ANY, wxT("保留时间(小时):")), 0, wxALIGN_CENTER_VERTICAL | wxRIGHT, 5);
    m_keepHoursCtrl = new wxSpinCtrl(this, wxID_ANY, wxEmptyString, wxDefaultPosition, wxSize(100, -1), wxSP_ARROW_KEYS, 0, 100000, static_cast<int>(entry->keep_hours.count()));
    keepSizer->Add(m_keepHoursCtrl, 0);
    mainSizer->Add(keepSizer, 0, wxEXPAND | wxLEFT | wxRIGHT, 10);
    
    // 包含规则
    mainSizer->Add(new wxStaticText(this, wxID_ANY, wxT("包含规则 (分号分隔):")), 0, wxLEFT | wxRIGHT | wxTOP, 10);
    m_includesCtrl = new wxTextCtrl(this, wxID_ANY, wxString::FromUTF8(entry->includes), wxDefaultPosition, wxSize(-1, -1));
    mainSizer->Add(m_includesCtrl, 0, wxEXPAND | wxLEFT | wxRIGHT, 10);
    
    // 排除规则
    mainSizer->Add(new wxStaticText(this, wxID_ANY, wxT("排除规则 (分号分隔):")), 0, wxLEFT | wxRIGHT | wxTOP, 10);
    m_excludesCtrl = new wxTextCtrl(this, wxID_ANY, wxString::FromUTF8(entry->excludes), wxDefaultPosition, wxSize(-1, -1));
    mainSizer->Add(m_excludesCtrl, 0, wxEXPAND | wxLEFT | wxRIGHT, 10);
    
    // 启用
    m_enableCtrl = new wxCheckBox(this, wxID_ANY, wxT("启用此配置"));
    m_enableCtrl->SetValue(entry->enable);
    mainSizer->Add(m_enableCtrl, 0, wxALL, 10);
    
    // 原地删除
    m_deleteInplaceCtrl = new wxCheckBox(this, wxID_ANY, wxT("原地删除(不存放到预删除目录)"));
    m_deleteInplaceCtrl->SetValue(entry->delete_inplace);
    mainSizer->Add(m_deleteInplaceCtrl, 0, wxALL, 10);
    
    // 分隔线
    mainSizer->Add(new wxStaticLine(this), 0, wxEXPAND | wxLEFT | wxRIGHT, 10);
    
    // 按钮
    wxBoxSizer* btnSizer = new wxBoxSizer(wxHORIZONTAL);
    wxButton* okBtn = new wxButton(this, wxID_OK, wxT("确定"));
    wxButton* cancelBtn = new wxButton(this, wxID_CANCEL, wxT("取消"));
    okBtn->Bind(wxEVT_BUTTON, &ConfigEditDialog::OnOK, this);
    cancelBtn->Bind(wxEVT_BUTTON, &ConfigEditDialog::OnCancel, this);
    btnSizer->Add(okBtn, 0, wxRIGHT, 10);
    btnSizer->Add(cancelBtn, 0);
    mainSizer->Add(btnSizer, 0, wxALIGN_CENTER | wxALL, 10);
    
    SetSizer(mainSizer);
    Centre();
}

void ConfigEditDialog::OnOK(wxCommandEvent& event)
{
    m_entry->dir_name = m_dirNameCtrl->GetValue().ToStdString();
    m_entry->keep_hours = std::chrono::hours(m_keepHoursCtrl->GetValue());
    m_entry->includes = m_includesCtrl->GetValue().ToStdString();
    m_entry->excludes = m_excludesCtrl->GetValue().ToStdString();
    m_entry->enable = m_enableCtrl->GetValue();
    m_entry->delete_inplace = m_deleteInplaceCtrl->GetValue();
    m_modified = true;
    EndModal(wxID_OK);
}

void ConfigEditDialog::OnCancel(wxCommandEvent& event)
{
    EndModal(wxID_CANCEL);
}

void ConfigEditDialog::OnBrowseDir(wxCommandEvent& event)
{
    wxString defaultPath = m_dirNameCtrl->GetValue();
    if (defaultPath.IsEmpty() && !m_rootDir.empty()) {
        defaultPath = wxString::FromUTF8(m_rootDir);
    }
    
    wxDirDialog dlg(this, wxT("选择目录"), defaultPath, wxDD_DEFAULT_STYLE | wxDD_DIR_MUST_EXIST);
    if (dlg.ShowModal() == wxID_OK) {
        m_dirNameCtrl->SetValue(dlg.GetPath());
    }
}

// ============================================================================
// MyFrame 实现 - 构造函数和界面布局
// ============================================================================

MyFrame::MyFrame()
    : wxFrame(nullptr, wxID_ANY, wxT("ProgramNanny 文件管理工具 v") + APP_VERSION, 
              wxDefaultPosition, wxSize(900, 700))
{
    // 创建菜单栏
    wxMenu* menuFile = new wxMenu;
    menuFile->Append(ID_Open, wxT("打开配置(&O)\tCtrl+O"));
    menuFile->Append(ID_Save, wxT("保存配置(&S)\tCtrl+S"));
    menuFile->Append(ID_SaveAs, wxT("另存为(&A)..."));
    menuFile->AppendSeparator();
    menuFile->Append(wxID_EXIT, wxT("退出(&X)\tAlt+F4"));
    
    wxMenu* menuHelp = new wxMenu;
    menuHelp->Append(wxID_ABOUT, wxT("关于(&A)"));
    
    wxMenuBar* menuBar = new wxMenuBar;
    menuBar->Append(menuFile, wxT("文件(&F)"));
    menuBar->Append(menuHelp, wxT("帮助(&H)"));
    SetMenuBar(menuBar);
    
    // 绑定菜单事件
    Bind(wxEVT_MENU, &MyFrame::OnOpen, this, ID_Open);
    Bind(wxEVT_MENU, &MyFrame::OnSave, this, ID_Save);
    Bind(wxEVT_MENU, &MyFrame::OnSaveAs, this, ID_SaveAs);
    Bind(wxEVT_MENU, &MyFrame::OnExit, this, wxID_EXIT);
    Bind(wxEVT_MENU, &MyFrame::OnAbout, this, wxID_ABOUT);
    
    // 创建状态栏
    CreateStatusBar(2);
    SetStatusText(wxT("就绪"));
    
    // 主面板
    wxPanel* mainPanel = new wxPanel(this);
    wxBoxSizer* mainSizer = new wxBoxSizer(wxVERTICAL);
    
    // 创建 Notebook
    m_notebook = new wxNotebook(mainPanel, wxID_ANY);
    
    // ========== 配置编辑页 ==========
    wxPanel* configPage = new wxPanel(m_notebook);
    wxBoxSizer* configSizer = new wxBoxSizer(wxVERTICAL);
    
    // 根目录
    wxBoxSizer* rootDirSizer = new wxBoxSizer(wxHORIZONTAL);
    rootDirSizer->Add(new wxStaticText(configPage, wxID_ANY, wxT("根目录:")), 0, wxALIGN_CENTER_VERTICAL | wxRIGHT, 5);
    m_rootDirCtrl = new wxTextCtrl(configPage, wxID_ANY, wxEmptyString, wxDefaultPosition, wxSize(400, -1));
    rootDirSizer->Add(m_rootDirCtrl, 1, wxEXPAND);
    wxButton* browseRootBtn = new wxButton(configPage, ID_BrowseRootDir, wxT("浏览..."));
    rootDirSizer->Add(browseRootBtn, 0, wxLEFT, 5);
    configSizer->Add(rootDirSizer, 0, wxEXPAND | wxALL, 10);
    
    // 配置列表
    configSizer->Add(new wxStaticText(configPage, wxID_ANY, wxT("配置项列表:")), 0, wxLEFT, 10);
    
    m_configListCtrl = new wxDataViewListCtrl(configPage, wxID_ANY, wxDefaultPosition, wxSize(-1, 250));
    m_configListCtrl->AppendToggleColumn(wxT("启用"), wxDATAVIEW_CELL_ACTIVATABLE, 50);
    m_configListCtrl->AppendToggleColumn(wxT("原地删除"), wxDATAVIEW_CELL_ACTIVATABLE, 60);
    m_configListCtrl->AppendTextColumn(wxT("目录名称"), wxDATAVIEW_CELL_INERT, 250);
    m_configListCtrl->AppendTextColumn(wxT("保留时间(小时)"), wxDATAVIEW_CELL_INERT, 100);
    m_configListCtrl->AppendTextColumn(wxT("包含规则"), wxDATAVIEW_CELL_INERT, 150);
    m_configListCtrl->AppendTextColumn(wxT("排除规则"), wxDATAVIEW_CELL_INERT, 150);
    m_configListCtrl->Bind(wxEVT_DATAVIEW_ITEM_ACTIVATED, &MyFrame::OnConfigItemActivated, this);
    configSizer->Add(m_configListCtrl, 1, wxEXPAND | wxLEFT | wxRIGHT, 10);
    
    // 配置操作按钮
    wxBoxSizer* configBtnSizer = new wxBoxSizer(wxHORIZONTAL);

    wxButton* addBtn = new wxButton(configPage, ID_AddConfig, wxT("添加"));
    wxButton* editBtn = new wxButton(configPage, ID_EditConfig, wxT("编辑"));
    wxButton* delBtn = new wxButton(configPage, ID_DeleteConfig, wxT("删除"));
    wxButton* saveBtn = new wxButton(configPage, ID_SaveConfigButton, wxT("保存"));

    // 为按钮设置图标（使用系统内置图标，避免引入资源文件）
    wxBitmap addBmp = GetBtnBmp(wxART_PLUS);
    wxBitmap editBmp = GetBtnBmp(wxART_EDIT);
    wxBitmap delBmp = GetBtnBmp(wxART_DELETE);
    wxBitmap saveBmp = GetBtnBmp(wxART_FILE_SAVE);

    if (addBmp.IsOk()) addBtn->SetBitmap(addBmp);
    if (editBmp.IsOk()) editBtn->SetBitmap(editBmp);
    if (delBmp.IsOk()) delBtn->SetBitmap(delBmp);
    if (saveBmp.IsOk()) saveBtn->SetBitmap(saveBmp);

    configBtnSizer->Add(addBtn, 0, wxRIGHT, 5);
    configBtnSizer->Add(editBtn, 0, wxRIGHT, 5);
    configBtnSizer->Add(delBtn, 0, wxRIGHT, 5);
    configBtnSizer->AddStretchSpacer(1);
    configBtnSizer->Add(saveBtn, 0);

    configSizer->Add(configBtnSizer, 0, wxEXPAND | wxALL, 10);
    
    configPage->SetSizer(configSizer);
    m_notebook->AddPage(configPage, wxT("配置编辑"));
    
    // ========== 命令执行页 ==========
    wxPanel* cmdPage = new wxPanel(m_notebook);
    wxBoxSizer* cmdSizer = new wxBoxSizer(wxVERTICAL);
    
    // 执行操作按钮组
    wxStaticBoxSizer* execBox = new wxStaticBoxSizer(wxVERTICAL, cmdPage, wxT("执行操作"));
    wxBoxSizer* execBtnSizer = new wxBoxSizer(wxHORIZONTAL);
    wxButton* preDeleteBtn = new wxButton(cmdPage, ID_PreDelete, wxT("执行预删除"));
    wxButton* cleanUpBtn = new wxButton(cmdPage, ID_CleanUpPreDeleted, wxT("清理预删除文件"));
    execBtnSizer->Add(preDeleteBtn, 0, wxRIGHT, 10);
    execBtnSizer->Add(cleanUpBtn, 0);
    execBox->Add(execBtnSizer, 0, wxALL, 10);
    cmdSizer->Add(execBox, 0, wxEXPAND | wxALL, 10);
    
    // 计划任务 - 创建
    wxStaticBoxSizer* createTaskBox = new wxStaticBoxSizer(wxVERTICAL, cmdPage, wxT("创建计划任务"));

    // 预删除任务配置
    wxBoxSizer* preDelConfigSizer = new wxBoxSizer(wxHORIZONTAL);
    preDelConfigSizer->Add(new wxStaticText(cmdPage, wxID_ANY, wxT("预删除频率:")), 0, wxALIGN_CENTER_VERTICAL | wxRIGHT, 5);
    wxArrayString scheduleChoices;
    scheduleChoices.Add(wxT("MINUTE"));
    scheduleChoices.Add(wxT("HOURLY"));
    scheduleChoices.Add(wxT("DAILY"));
    scheduleChoices.Add(wxT("WEEKLY"));
    scheduleChoices.Add(wxT("MONTHLY"));
    m_preDeleteScheduleChoice = new wxChoice(cmdPage, wxID_ANY, wxDefaultPosition, wxDefaultSize, scheduleChoices);
    m_preDeleteScheduleChoice->SetStringSelection(wxT("DAILY"));
    preDelConfigSizer->Add(m_preDeleteScheduleChoice, 0, wxRIGHT, 15);

    preDelConfigSizer->Add(new wxStaticText(cmdPage, wxID_ANY, wxT("预删除时间(HH:MM):")), 0, wxALIGN_CENTER_VERTICAL | wxRIGHT, 5);
    m_preDeleteTimeCtrl = new wxTextCtrl(cmdPage, wxID_ANY, wxT("01:00"), wxDefaultPosition, wxSize(60, -1));
    preDelConfigSizer->Add(m_preDeleteTimeCtrl, 0, wxRIGHT, 15);
    createTaskBox->Add(preDelConfigSizer, 0, wxALL, 5);

    // 清理任务配置
    wxBoxSizer* cleanConfigSizer = new wxBoxSizer(wxHORIZONTAL);
    cleanConfigSizer->Add(new wxStaticText(cmdPage, wxID_ANY, wxT("清理任务频率:")), 0, wxALIGN_CENTER_VERTICAL | wxRIGHT, 5);
    m_cleanUpScheduleChoice = new wxChoice(cmdPage, wxID_ANY, wxDefaultPosition, wxDefaultSize, scheduleChoices);
    m_cleanUpScheduleChoice->SetStringSelection(wxT("WEEKLY"));
    cleanConfigSizer->Add(m_cleanUpScheduleChoice, 0, wxRIGHT, 15);

    cleanConfigSizer->Add(new wxStaticText(cmdPage, wxID_ANY, wxT("清理任务时间(HH:MM):")), 0, wxALIGN_CENTER_VERTICAL | wxRIGHT, 5);
    m_cleanUpTimeCtrl = new wxTextCtrl(cmdPage, wxID_ANY, wxT("02:00"), wxDefaultPosition, wxSize(60, -1));
    cleanConfigSizer->Add(m_cleanUpTimeCtrl, 0, wxRIGHT, 15);
    createTaskBox->Add(cleanConfigSizer, 0, wxALL, 5);

    wxBoxSizer* createBtnSizer = new wxBoxSizer(wxHORIZONTAL);
    wxButton* createPreDelBtn = new wxButton(cmdPage, ID_CreateTaskPreDelete, wxT("创建预删除任务"));
    wxButton* createCleanBtn = new wxButton(cmdPage, ID_CreateTaskCleanUp, wxT("创建清理任务"));
    wxButton* createAllBtn = new wxButton(cmdPage, ID_CreateTaskAll, wxT("创建全部任务"));
    createBtnSizer->Add(createPreDelBtn, 0, wxRIGHT, 10);
    createBtnSizer->Add(createCleanBtn, 0, wxRIGHT, 10);
    createBtnSizer->Add(createAllBtn, 0);
    createTaskBox->Add(createBtnSizer, 0, wxALL, 10);
    cmdSizer->Add(createTaskBox, 0, wxEXPAND | wxLEFT | wxRIGHT, 10);
    
    // 计划任务 - 删除
    wxStaticBoxSizer* removeTaskBox = new wxStaticBoxSizer(wxVERTICAL, cmdPage, wxT("删除计划任务"));
    wxBoxSizer* removeBtnSizer = new wxBoxSizer(wxHORIZONTAL);
    wxButton* removePreDelBtn = new wxButton(cmdPage, ID_RemoveTaskPreDelete, wxT("删除预删除任务"));
    wxButton* removeCleanBtn = new wxButton(cmdPage, ID_RemoveTaskCleanUp, wxT("删除清理任务"));
    wxButton* removeAllBtn = new wxButton(cmdPage, ID_RemoveTaskAll, wxT("删除全部任务"));
    removeBtnSizer->Add(removePreDelBtn, 0, wxRIGHT, 10);
    removeBtnSizer->Add(removeCleanBtn, 0, wxRIGHT, 10);
    removeBtnSizer->Add(removeAllBtn, 0);
    removeTaskBox->Add(removeBtnSizer, 0, wxALL, 10);
    cmdSizer->Add(removeTaskBox, 0, wxEXPAND | wxLEFT | wxRIGHT, 10);
    
    cmdPage->SetSizer(cmdSizer);
    m_notebook->AddPage(cmdPage, wxT("命令执行"));
    
    mainSizer->Add(m_notebook, 1, wxEXPAND | wxALL, 5);
    
    // ========== 日志输出区 ==========
    wxStaticBoxSizer* logBox = new wxStaticBoxSizer(wxVERTICAL, mainPanel, wxT("日志输出"));
    m_logCtrl = new wxTextCtrl(mainPanel, wxID_ANY, wxEmptyString, wxDefaultPosition, wxSize(-1, 150),
                               wxTE_MULTILINE | wxTE_READONLY | wxTE_RICH2 | wxHSCROLL);
    logBox->Add(m_logCtrl, 1, wxEXPAND | wxALL, 5);
    wxButton* clearLogBtn = new wxButton(mainPanel, ID_ClearLog, wxT("清空日志"));
    logBox->Add(clearLogBtn, 0, wxALIGN_RIGHT | wxRIGHT | wxBOTTOM, 5);
    mainSizer->Add(logBox, 0, wxEXPAND | wxLEFT | wxRIGHT | wxBOTTOM, 5);
    
    mainPanel->SetSizer(mainSizer);
    
    // 绑定按钮事件
    Bind(wxEVT_BUTTON, &MyFrame::OnBrowseRootDir, this, ID_BrowseRootDir);
    Bind(wxEVT_BUTTON, &MyFrame::OnAddConfig, this, ID_AddConfig);
    Bind(wxEVT_BUTTON, &MyFrame::OnEditConfig, this, ID_EditConfig);
    Bind(wxEVT_BUTTON, &MyFrame::OnDeleteConfig, this, ID_DeleteConfig);
    Bind(wxEVT_BUTTON, &MyFrame::OnSave, this, ID_SaveConfigButton);

    // 命令执行页按钮
    Bind(wxEVT_BUTTON, &MyFrame::OnPreDelete, this, ID_PreDelete);
    Bind(wxEVT_BUTTON, &MyFrame::OnCleanUpPreDeleted, this, ID_CleanUpPreDeleted);
    Bind(wxEVT_BUTTON, &MyFrame::OnCreateTaskPreDelete, this, ID_CreateTaskPreDelete);
    Bind(wxEVT_BUTTON, &MyFrame::OnCreateTaskCleanUp, this, ID_CreateTaskCleanUp);
    Bind(wxEVT_BUTTON, &MyFrame::OnCreateTaskAll, this, ID_CreateTaskAll);
    Bind(wxEVT_BUTTON, &MyFrame::OnRemoveTaskPreDelete, this, ID_RemoveTaskPreDelete);
    Bind(wxEVT_BUTTON, &MyFrame::OnRemoveTaskCleanUp, this, ID_RemoveTaskCleanUp);
    Bind(wxEVT_BUTTON, &MyFrame::OnRemoveTaskAll, this, ID_RemoveTaskAll);

    // 日志区按钮
    Bind(wxEVT_BUTTON, &MyFrame::OnClearLog, this, ID_ClearLog);

    // 自动加载当前生效的配置文件（与命令行 --pre-delete 使用相同的查找逻辑）
    std::string effectivePath = getAbslutePath("config.json");
    wxString defaultConfig = wxString::FromUTF8(effectivePath);
    if (!defaultConfig.IsEmpty() && wxFileExists(defaultConfig)) {
        LoadConfig(defaultConfig);
        AppendLog(wxT("自动加载生效配置: ") + defaultConfig);
    } else {
        AppendLog(wxT("未找到默认配置文件 config.json，请通过菜单打开配置文件"));
    }

    // 初始化读取已存在的任务
    std::wstring preDel_sc, preDel_st;
    if (WinTaskManager::getScheduledTaskInfo(PRE_DELETE_TASK_NAME_GUI, preDel_sc, preDel_st)) {
        if (!preDel_sc.empty()) m_preDeleteScheduleChoice->SetStringSelection(wxString(preDel_sc));
        if (!preDel_st.empty()) m_preDeleteTimeCtrl->SetValue(wxString(preDel_st));
        AppendLog(wxT("已初始化读取预删除任务: ") + wxString(preDel_sc) + wxT(" ") + wxString(preDel_st));
    }

    std::wstring cleanUp_sc, cleanUp_st;
    if (WinTaskManager::getScheduledTaskInfo(CLEAN_UP_TASK_NAME_GUI, cleanUp_sc, cleanUp_st)) {
        if (!cleanUp_sc.empty()) m_cleanUpScheduleChoice->SetStringSelection(wxString(cleanUp_sc));
        if (!cleanUp_st.empty()) m_cleanUpTimeCtrl->SetValue(wxString(cleanUp_st));
        AppendLog(wxT("已初始化读取清理任务: ") + wxString(cleanUp_sc) + wxT(" ") + wxString(cleanUp_st));
    }

    Centre();
    AppendLog(wxT("程序启动完成"));
}

MyFrame::~MyFrame()
{
}

// ============================================================================
// MyFrame 辅助函数
// ============================================================================

void MyFrame::AppendLog(const wxString& message)
{
    wxDateTime now = wxDateTime::Now();
    wxString timestamp = now.Format("[%Y-%m-%d %H:%M:%S] ");
    m_logCtrl->AppendText(timestamp + message + "\n");
    m_logCtrl->ShowPosition(m_logCtrl->GetLastPosition());
}

void MyFrame::SetModified(bool modified)
{
    m_modified = modified;
    wxString title = wxT("ProgramNanny 文件管理工具 v") + APP_VERSION;
    if (!m_currentFilePath.IsEmpty()) {
        title += wxT(" - ") + m_currentFilePath;
    }
    if (m_modified) {
        title += wxT(" *");
    }
    SetTitle(title);
}

void MyFrame::RefreshConfigList()
{
    m_configListCtrl->DeleteAllItems();

    std::filesystem::path rootPath(m_rootConfig.root_dir);

    for (const auto& config : m_rootConfig.configs) {
        wxVector<wxVariant> data;
        data.push_back(wxVariant(config.enable));
        data.push_back(wxVariant(config.delete_inplace));

        // 目录显示：如果在 root_dir 下，优先显示相对路径
        std::string displayDir = config.dir_name;
        try {
            std::filesystem::path dirPath(config.dir_name);
            if (!m_rootConfig.root_dir.empty() && dirPath.is_absolute()) {
                std::error_code ec;
                auto rel = std::filesystem::relative(dirPath, rootPath, ec);
                if (!ec) {
                    auto native = rel.native();
                    if (!native.empty() && native.find(L"..") == std::wstring::npos) {
                        displayDir = rel.string();
                    }
                }
            }
        } catch (...) {
            // 出现异常则直接使用原始值
        }

        data.push_back(wxVariant(wxString::FromUTF8(displayDir)));
        data.push_back(wxVariant(wxString::Format("%lld", static_cast<long long>(config.keep_hours.count()))));
        data.push_back(wxVariant(wxString::FromUTF8(config.includes)));
        data.push_back(wxVariant(wxString::FromUTF8(config.excludes)));
        m_configListCtrl->AppendItem(data);
    }
}

void MyFrame::LoadConfig(const wxString& filePath)
{
    std::string path = filePath.ToStdString();
    RootConfig config;
    
    if (readConfig(path, config)) {
        m_rootConfig = config;
        m_currentFilePath = filePath;
        m_rootDirCtrl->SetValue(wxString::FromUTF8(m_rootConfig.root_dir));
        RefreshConfigList();
        SetModified(false);
        AppendLog(wxT("已加载配置文件: ") + filePath);
        SetStatusText(wxT("已加载: ") + filePath);
    } else {
        wxMessageBox(wxT("无法加载配置文件: ") + filePath, wxT("错误"), wxOK | wxICON_ERROR);
        AppendLog(wxT("加载配置文件失败: ") + filePath);
    }
}

void MyFrame::SaveConfig(const wxString& filePath)
{
    // 更新 root_dir
    m_rootConfig.root_dir = m_rootDirCtrl->GetValue().ToStdString();
    std::filesystem::path rootPath(m_rootConfig.root_dir);

    // 写入 JSON
    try {
        json j;
        j["root_dir"] = m_rootConfig.root_dir;
        j["configs"] = json::array();
        
        for (auto config : m_rootConfig.configs) {
            // 如果目录在 root_dir 之下，则保存为相对路径
            try {
                std::filesystem::path dirPath(config.dir_name);
                if (!m_rootConfig.root_dir.empty() && dirPath.is_absolute()) {
                    std::error_code ec;
                    auto rel = std::filesystem::relative(dirPath, rootPath, ec);
                    if (!ec) {
                        auto native = rel.native();
                        if (!native.empty() && native.find(L"..") == std::wstring::npos) {
                            config.dir_name = rel.string();
                        }
                    }
                }
            } catch (...) {
                // 路径异常时，保持原样
            }

            json entry;
            entry["dir_name"] = config.dir_name;
            entry["keep_hours"] = config.keep_hours.count();
            entry["includes"] = config.includes;
            entry["excludes"] = config.excludes;
            entry["enable"] = config.enable;
            entry["delete_inplace"] = config.delete_inplace;
            j["configs"].push_back(entry);
        }
        
        std::ofstream file(filePath.ToStdString());
        if (file.is_open()) {
            file << j.dump(2);
            file.close();
            m_currentFilePath = filePath;
            SetModified(false);
            AppendLog(wxT("已保存配置文件: ") + filePath);
            SetStatusText(wxT("已保存: ") + filePath);
        } else {
            throw std::runtime_error("无法打开文件进行写入");
        }
    } catch (const std::exception& e) {
        wxMessageBox(wxString::Format(wxT("保存配置文件失败: %s"), e.what()), wxT("错误"), wxOK | wxICON_ERROR);
        AppendLog(wxT("保存配置文件失败: ") + wxString::FromUTF8(e.what()));
    }
}

// ============================================================================
// 菜单事件处理
// ============================================================================

void MyFrame::OnOpen(wxCommandEvent& event)
{
    wxFileDialog dlg(this, wxT("打开配置文件"), wxEmptyString, wxEmptyString,
                     wxT("JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*"),
                     wxFD_OPEN | wxFD_FILE_MUST_EXIST);
    
    if (dlg.ShowModal() == wxID_OK) {
        LoadConfig(dlg.GetPath());
    }
}

void MyFrame::OnSave(wxCommandEvent& event)
{
    if (m_currentFilePath.IsEmpty()) {
        OnSaveAs(event);
    } else {
        SaveConfig(m_currentFilePath);
    }
}

void MyFrame::OnSaveAs(wxCommandEvent& event)
{
    wxFileDialog dlg(this, wxT("保存配置文件"), wxEmptyString, "config.json",
                     wxT("JSON 文件 (*.json)|*.json|所有文件 (*.*)|*.*"),
                     wxFD_SAVE | wxFD_OVERWRITE_PROMPT);
    
    if (dlg.ShowModal() == wxID_OK) {
        SaveConfig(dlg.GetPath());
    }
}

void MyFrame::OnExit(wxCommandEvent& event)
{
    if (m_modified) {
        int answer = wxMessageBox(wxT("配置已修改，是否保存？"), wxT("确认"),
                                   wxYES_NO | wxCANCEL | wxICON_QUESTION);
        if (answer == wxYES) {
            OnSave(event);
        } else if (answer == wxCANCEL) {
            return;
        }
    }
    Close(true);
}

void MyFrame::OnAbout(wxCommandEvent& event)
{
    wxString msg = wxString::Format(
        wxT("ProgramNanny 文件管理工具\n\n")
        wxT("版本: %s\n\n")
        wxT("功能:\n")
        wxT("- 根据配置自动清理过期文件\n")
        wxT("- 支持 Windows 计划任务\n")
        wxT("- 预删除机制，安全可靠"),
        APP_VERSION);
    wxMessageBox(msg, wxT("关于"), wxOK | wxICON_INFORMATION);
}

// ============================================================================
// 配置编辑事件处理
// ============================================================================

void MyFrame::OnBrowseRootDir(wxCommandEvent& event)
{
    wxDirDialog dlg(this, wxT("选择根目录"), m_rootDirCtrl->GetValue(),
                    wxDD_DEFAULT_STYLE | wxDD_DIR_MUST_EXIST);
    if (dlg.ShowModal() == wxID_OK) {
        m_rootDirCtrl->SetValue(dlg.GetPath());
        m_rootConfig.root_dir = dlg.GetPath().ToStdString();
        SetModified(true);
    }
}

void MyFrame::OnAddConfig(wxCommandEvent& event)
{
    ConfigEntry newEntry;
    newEntry.dir_name = "";
    newEntry.keep_hours = std::chrono::hours(24);
    newEntry.includes = "";
    newEntry.excludes = "";
    newEntry.enable = true;
    
    ConfigEditDialog dlg(this, &newEntry, m_rootConfig.root_dir);
    if (dlg.ShowModal() == wxID_OK && dlg.IsModified()) {
        m_rootConfig.configs.push_back(newEntry);
        RefreshConfigList();
        SetModified(true);
        AppendLog(wxT("已添加配置项: ") + wxString::FromUTF8(newEntry.dir_name));
    }
}

void MyFrame::OnEditConfig(wxCommandEvent& event)
{
    int sel = m_configListCtrl->GetSelectedRow();
    if (sel == wxNOT_FOUND) {
        wxMessageBox(wxT("请先选择一个配置项"), wxT("提示"), wxOK | wxICON_INFORMATION);
        return;
    }
    
    ConfigEntry& entry = m_rootConfig.configs[sel];
    ConfigEditDialog dlg(this, &entry, m_rootConfig.root_dir);
    if (dlg.ShowModal() == wxID_OK && dlg.IsModified()) {
        RefreshConfigList();
        SetModified(true);
        AppendLog(wxT("已修改配置项: ") + wxString::FromUTF8(entry.dir_name));
    }
}

void MyFrame::OnDeleteConfig(wxCommandEvent& event)
{
    int sel = m_configListCtrl->GetSelectedRow();
    if (sel == wxNOT_FOUND) {
        wxMessageBox(wxT("请先选择一个配置项"), wxT("提示"), wxOK | wxICON_INFORMATION);
        return;
    }
    
    int answer = wxMessageBox(wxT("确定要删除选中的配置项吗？"), wxT("确认"),
                               wxYES_NO | wxICON_QUESTION);
    if (answer == wxYES) {
        wxString dirName = wxString::FromUTF8(m_rootConfig.configs[sel].dir_name);
        m_rootConfig.configs.erase(m_rootConfig.configs.begin() + sel);
        RefreshConfigList();
        SetModified(true);
        AppendLog(wxT("已删除配置项: ") + dirName);
    }
}

void MyFrame::OnConfigItemActivated(wxDataViewEvent& event)
{
    wxCommandEvent cmdEvent;
    OnEditConfig(cmdEvent);
}

// ============================================================================
// 命令执行事件处理
// ============================================================================

void MyFrame::OnPreDelete(wxCommandEvent& event)
{
    AppendLog(wxT("开始执行预删除操作..."));
    SetStatusText(wxT("正在执行预删除..."));
    wxBusyCursor wait;
    
    // 先保存当前配置
    if (m_modified && !m_currentFilePath.IsEmpty()) {
        SaveConfig(m_currentFilePath);
    }
    
    std::string configFile = m_currentFilePath.IsEmpty() ? "config.json" : m_currentFilePath.ToStdString();
    
    bool result = DeleteOldFilesByConfigFile(configFile);
    
    if (result) {
        AppendLog(wxT("预删除操作完成"));
        SetStatusText(wxT("预删除完成"));
        wxMessageBox(wxT("预删除操作完成！"), wxT("完成"), wxOK | wxICON_INFORMATION);
    } else {
        AppendLog(wxT("预删除操作失败"));
        SetStatusText(wxT("预删除失败"));
        wxMessageBox(wxT("预删除操作失败，请查看日志"), wxT("错误"), wxOK | wxICON_ERROR);
    }
}

void MyFrame::OnCleanUpPreDeleted(wxCommandEvent& event)
{
    AppendLog(wxT("开始清理预删除文件..."));
    SetStatusText(wxT("正在清理预删除文件..."));
    wxBusyCursor wait;
    
    bool result = CleanUpPreDeletedFiles();
    
    if (result) {
        AppendLog(wxT("清理预删除文件完成"));
        SetStatusText(wxT("清理完成"));
        wxMessageBox(wxT("清理预删除文件完成！"), wxT("完成"), wxOK | wxICON_INFORMATION);
    } else {
        AppendLog(wxT("清理预删除文件失败"));
        SetStatusText(wxT("清理失败"));
        wxMessageBox(wxT("清理预删除文件失败，请查看日志"), wxT("错误"), wxOK | wxICON_ERROR);
    }
}

void MyFrame::OnCreateTaskPreDelete(wxCommandEvent& event)
{
    AppendLog(wxT("正在创建预删除计划任务..."));
    SetStatusText(wxT("正在创建计划任务..."));
    wxBusyCursor wait;

    std::wstring sc = m_preDeleteScheduleChoice->GetStringSelection().ToStdWstring();
    std::wstring st = m_preDeleteTimeCtrl->GetValue().ToStdWstring();

    try {
        WinTaskManager::createScheduledTask(PRE_DELETE_TASK_NAME_GUI, L"", L"--pre-delete", sc, st);
        AppendLog(wxT("预删除计划任务创建成功"));
        SetStatusText(wxT("计划任务创建成功"));
        wxMessageBox(wxT("预删除计划任务创建成功！"), wxT("完成"), wxOK | wxICON_INFORMATION);
    } catch (const std::exception& e) {
        AppendLog(wxT("创建计划任务失败: ") + wxString::FromUTF8(e.what()));
        SetStatusText(wxT("创建计划任务失败"));
        wxMessageBox(wxT("创建计划任务失败"), wxT("错误"), wxOK | wxICON_ERROR);
    }
}

void MyFrame::OnCreateTaskCleanUp(wxCommandEvent& event)
{
    AppendLog(wxT("正在创建清理计划任务..."));
    SetStatusText(wxT("正在创建计划任务..."));
    wxBusyCursor wait;

    std::wstring sc = m_cleanUpScheduleChoice->GetStringSelection().ToStdWstring();
    std::wstring st = m_cleanUpTimeCtrl->GetValue().ToStdWstring();

    try {
        WinTaskManager::createScheduledTask(CLEAN_UP_TASK_NAME_GUI, L"", L"--clean-up-pre-deleted", sc, st);
        AppendLog(wxT("清理计划任务创建成功"));
        SetStatusText(wxT("计划任务创建成功"));
        wxMessageBox(wxT("清理计划任务创建成功！"), wxT("完成"), wxOK | wxICON_INFORMATION);
    } catch (const std::exception& e) {
        AppendLog(wxT("创建计划任务失败: ") + wxString::FromUTF8(e.what()));
        SetStatusText(wxT("创建计划任务失败"));
        wxMessageBox(wxT("创建计划任务失败"), wxT("错误"), wxOK | wxICON_ERROR);
    }
}

void MyFrame::OnCreateTaskAll(wxCommandEvent& event)
{
    AppendLog(wxT("正在创建所有计划任务..."));
    SetStatusText(wxT("正在创建计划任务..."));
    wxBusyCursor wait;

    std::wstring preDel_sc = m_preDeleteScheduleChoice->GetStringSelection().ToStdWstring();
    std::wstring preDel_st = m_preDeleteTimeCtrl->GetValue().ToStdWstring();

    std::wstring cleanUp_sc = m_cleanUpScheduleChoice->GetStringSelection().ToStdWstring();
    std::wstring cleanUp_st = m_cleanUpTimeCtrl->GetValue().ToStdWstring();

    try {
        WinTaskManager::createScheduledTask(PRE_DELETE_TASK_NAME_GUI, L"", L"--pre-delete", preDel_sc, preDel_st);
        WinTaskManager::createScheduledTask(CLEAN_UP_TASK_NAME_GUI, L"", L"--clean-up-pre-deleted", cleanUp_sc, cleanUp_st);
        AppendLog(wxT("所有计划任务创建成功"));
        SetStatusText(wxT("计划任务创建成功"));
        wxMessageBox(wxT("所有计划任务创建成功！"), wxT("完成"), wxOK | wxICON_INFORMATION);
    } catch (const std::exception& e) {
        AppendLog(wxT("创建计划任务失败: ") + wxString::FromUTF8(e.what()));
        SetStatusText(wxT("创建计划任务失败"));
        wxMessageBox(wxT("创建计划任务失败"), wxT("错误"), wxOK | wxICON_ERROR);
    }
}

void MyFrame::OnRemoveTaskPreDelete(wxCommandEvent& event)
{
    AppendLog(wxT("正在删除预删除计划任务..."));
    SetStatusText(wxT("正在删除计划任务..."));
    wxBusyCursor wait;
    
    try {
        WinTaskManager::removeScheduledTask(PRE_DELETE_TASK_NAME_GUI);
        AppendLog(wxT("预删除计划任务删除成功"));
        SetStatusText(wxT("计划任务删除成功"));
        wxMessageBox(wxT("预删除计划任务删除成功！"), wxT("完成"), wxOK | wxICON_INFORMATION);
    } catch (const std::exception& e) {
        AppendLog(wxT("删除计划任务失败: ") + wxString::FromUTF8(e.what()));
        SetStatusText(wxT("删除计划任务失败"));
        wxMessageBox(wxT("删除计划任务失败"), wxT("错误"), wxOK | wxICON_ERROR);
    }
}

void MyFrame::OnRemoveTaskCleanUp(wxCommandEvent& event)
{
    AppendLog(wxT("正在删除清理计划任务..."));
    SetStatusText(wxT("正在删除计划任务..."));
    wxBusyCursor wait;
    
    try {
        WinTaskManager::removeScheduledTask(CLEAN_UP_TASK_NAME_GUI);
        AppendLog(wxT("清理计划任务删除成功"));
        SetStatusText(wxT("计划任务删除成功"));
        wxMessageBox(wxT("清理计划任务删除成功！"), wxT("完成"), wxOK | wxICON_INFORMATION);
    } catch (const std::exception& e) {
        AppendLog(wxT("删除计划任务失败: ") + wxString::FromUTF8(e.what()));
        SetStatusText(wxT("删除计划任务失败"));
        wxMessageBox(wxT("删除计划任务失败"), wxT("错误"), wxOK | wxICON_ERROR);
    }
}

void MyFrame::OnRemoveTaskAll(wxCommandEvent& event)
{
    AppendLog(wxT("正在删除所有计划任务..."));
    SetStatusText(wxT("正在删除计划任务..."));
    wxBusyCursor wait;
    
    try {
        WinTaskManager::removeScheduledTask(PRE_DELETE_TASK_NAME_GUI);
        WinTaskManager::removeScheduledTask(CLEAN_UP_TASK_NAME_GUI);
        AppendLog(wxT("所有计划任务删除成功"));
        SetStatusText(wxT("计划任务删除成功"));
        wxMessageBox(wxT("所有计划任务删除成功！"), wxT("完成"), wxOK | wxICON_INFORMATION);
    } catch (const std::exception& e) {
        AppendLog(wxT("删除计划任务失败: ") + wxString::FromUTF8(e.what()));
        SetStatusText(wxT("删除计划任务失败"));
        wxMessageBox(wxT("删除计划任务失败"), wxT("错误"), wxOK | wxICON_ERROR);
    }
}

void MyFrame::OnClearLog(wxCommandEvent& event)
{
    m_logCtrl->Clear();
    AppendLog(wxT("日志已清空"));
}
