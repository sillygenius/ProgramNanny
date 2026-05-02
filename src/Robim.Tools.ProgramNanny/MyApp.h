#pragma once

#ifndef WX_PRECOMP
#include <wx/wx.h>
#endif

#include <wx/dataview.h>
#include <wx/spinctrl.h>
#include <wx/filedlg.h>
#include <wx/dirdlg.h>
#include <wx/notebook.h>
#include <wx/textctrl.h>
#include <wx/thread.h>
#include <wx/process.h>
#include <wx/choice.h>
#include <vector>
#include <string>
#include <functional>
#include "FileUtils.h"

class MyApp : public wxApp
{
public:
    virtual bool OnInit() override;
    static void StartAppWindow(int argc, char** argv);
};

// 配置编辑对话框
class ConfigEditDialog : public wxDialog
{
public:
    ConfigEditDialog(wxWindow* parent, ConfigEntry* entry, const std::string& rootDir);
    bool IsModified() const { return m_modified; }
    
private:
    void OnOK(wxCommandEvent& event);
    void OnCancel(wxCommandEvent& event);
    void OnBrowseDir(wxCommandEvent& event);
    
    ConfigEntry* m_entry;
    std::string m_rootDir;
    bool m_modified = false;
    
    wxTextCtrl* m_dirNameCtrl;
    wxSpinCtrl* m_keepHoursCtrl;
    wxTextCtrl* m_includesCtrl;
    wxTextCtrl* m_excludesCtrl;
    wxCheckBox* m_enableCtrl;
    wxCheckBox* m_deleteInplaceCtrl;
};

// 主窗口
class MyFrame : public wxFrame
{
public:
    MyFrame();
    ~MyFrame();

private:
    // 菜单事件
    void OnOpen(wxCommandEvent& event);
    void OnSave(wxCommandEvent& event);
    void OnSaveAs(wxCommandEvent& event);
    void OnExit(wxCommandEvent& event);
    void OnAbout(wxCommandEvent& event);
    
    // 配置编辑事件
    void OnAddConfig(wxCommandEvent& event);
    void OnEditConfig(wxCommandEvent& event);
    void OnDeleteConfig(wxCommandEvent& event);
    void OnBrowseRootDir(wxCommandEvent& event);
    void OnConfigItemActivated(wxDataViewEvent& event);
    
    // 命令执行事件
    void OnPreDelete(wxCommandEvent& event);
    void OnCleanUpPreDeleted(wxCommandEvent& event);
    void OnCreateTaskPreDelete(wxCommandEvent& event);
    void OnCreateTaskCleanUp(wxCommandEvent& event);
    void OnCreateTaskAll(wxCommandEvent& event);
    void OnRemoveTaskPreDelete(wxCommandEvent& event);
    void OnRemoveTaskCleanUp(wxCommandEvent& event);
    void OnRemoveTaskAll(wxCommandEvent& event);
    void OnClearLog(wxCommandEvent& event);
    
    // 辅助函数
    void LoadConfig(const wxString& filePath);
    void SaveConfig(const wxString& filePath);
    void RefreshConfigList();
    void AppendLog(const wxString& message);
    void SetModified(bool modified);
    
    // 控件
    wxTextCtrl* m_rootDirCtrl;
    wxDataViewListCtrl* m_configListCtrl;
    wxTextCtrl* m_logCtrl;
    wxNotebook* m_notebook;

    // 计划任务配置控件
    wxChoice* m_preDeleteScheduleChoice;
    wxTextCtrl* m_preDeleteTimeCtrl;
    wxChoice* m_cleanUpScheduleChoice;
    wxTextCtrl* m_cleanUpTimeCtrl;

    // 数据
    RootConfig m_rootConfig;
    wxString m_currentFilePath;
    bool m_modified = false;
};

// 菜单和按钮 ID
enum
{
    ID_Open = wxID_OPEN,
    ID_Save = wxID_SAVE,
    ID_SaveAs = wxID_SAVEAS,
    
    ID_AddConfig = wxID_HIGHEST + 1,
    ID_EditConfig,
    ID_DeleteConfig,
    ID_SaveConfigButton,
    ID_BrowseRootDir,
    
    ID_PreDelete,
    ID_CleanUpPreDeleted,
    ID_CreateTaskPreDelete,
    ID_CreateTaskCleanUp,
    ID_CreateTaskAll,
    ID_RemoveTaskPreDelete,
    ID_RemoveTaskCleanUp,
    ID_RemoveTaskAll,
    ID_ClearLog
};