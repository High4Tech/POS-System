using System.Windows;
using System.Windows.Controls;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Domain.Business;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Wpf.Localization;

namespace SupermarketPos.Wpf.Views;

public sealed class RetailPasswordRecoveryWindow : Window
{
    public RetailPasswordRecoveryWindow(IBusinessSetup setup, bool configure, string username)
    {
        Title=LocalizationManager.Instance[configure?"Recovery_Configure":"Recovery_Forgot"];
        SetResourceReference(StyleProperty,"FormDialogWindow");
        WindowStartupLocation=WindowStartupLocation.CenterOwner;
        FlowDirection=LocalizationManager.Instance.FlowDirection;
        var form=new BusinessForm();
        var user=new TextBox{Text=username,MaxLength=64,IsReadOnly=configure,FlowDirection=FlowDirection.LeftToRight};
        var question=new TextBox{MaxLength=200,IsReadOnly=!configure,TextWrapping=TextWrapping.Wrap};
        var current=new PasswordBox();var answer=new PasswordBox();var confirmAnswer=new PasswordBox();
        var password=new PasswordBox();var confirm=new PasswordBox();
        var status=new TextBlock{TextWrapping=TextWrapping.Wrap};
        form.Field("Login_Username","username",user,true);
        form.Field("Recovery_Question","question",question,true);
        if(configure)form.Password("Profile_CurrentPassword","current",current);
        form.Password("Recovery_Answer","answer",answer);
        if(configure)form.Password("Recovery_ConfirmAnswer","answerConfirm",confirmAnswer);
        else{form.Password("Profile_NewPassword","password",password);form.Password("Profile_ConfirmPassword","confirm",confirm);}
        form.Add("",BusinessForm.Label("Recovery_QuestionHelp"),true);
        var load=BusinessForm.Button("Recovery_ShowQuestion",async(sender,_)=>
        {
            var button=(Button)sender;button.IsEnabled=false;status.Text="";
            try
            {
                question.Text=await setup.RecoveryQuestionAsync(user.Text)??"";
                if(question.Text.Length==0)status.Text=LocalizationManager.Instance["Recovery_NotConfigured"];
                else answer.Focus();
            }
            catch(Exception ex){status.Text=LocalizationManager.Instance[ex is BusinessValidationException?ex.Message:"Setup_SaveFailed"];}
            finally{button.IsEnabled=true;}
        },"GhostButton");
        if(!configure)form.Add("",load,true);
        user.TextChanged+=(_,_)=>{if(!configure)question.Clear();};
        var save=BusinessForm.Button(configure?"Common_Save":"Recovery_Reset",async(sender,_)=>
        {
            var button=(Button)sender;button.IsEnabled=false;status.Text="";
            try
            {
                var errors=new Dictionary<string,string>();
                if(string.IsNullOrWhiteSpace(user.Text))errors["username"]="Validation_Required";
                if(configure)
                {
                    if(current.Password.Length==0)errors["current"]="Validation_Required";
                    try{BusinessSetup.ValidateRecoveryQuestion(question.Text,answer.Password);}
                    catch(BusinessValidationException ex){errors[ex.Message=="Recovery_QuestionInvalid"?"question":"answer"]=ex.Message;}
                    if(answer.Password!=confirmAnswer.Password)errors["answerConfirm"]="Recovery_AnswerMismatch";
                }
                else
                {
                    if(answer.Password.Length==0)errors["answer"]="Validation_Required";
                    try{BusinessSetup.ValidatePassword(password.Password);}catch(BusinessValidationException){errors["password"]="Setup_PasswordStrength";}
                    if(password.Password!=confirm.Password)errors["confirm"]="Profile_PasswordMismatch";
                }
                form.ShowErrors(errors,true);if(errors.Count>0)return;
                if(configure)await setup.SetRecoveryQuestionAsync(current.Password,question.Text,answer.Password);
                else await setup.RecoverWithAnswerAsync(user.Text,answer.Password,password.Password);
                current.Clear();answer.Clear();confirmAnswer.Clear();password.Clear();confirm.Clear();
                status.Text=LocalizationManager.Instance[configure?"Recovery_QuestionSaved":"Recovery_Done"];
            }
            catch(Exception ex)
            {
                var key=ex is BusinessValidationException?ex.Message:"Setup_SaveFailed";
                if(key is "Setup_RecoveryInvalid" or "Profile_CurrentInvalid")
                    form.ShowErrors(new Dictionary<string,string>{{configure?"current":"answer",key}},true);
                else status.Text=LocalizationManager.Instance[key];
            }
            finally{button.IsEnabled=true;}
        });
        save.IsDefault=true;form.Add("",save,true);form.Add("",status,true);
        form.Add("",BusinessForm.Button("Common_Close",(_,_)=>Close(),"GhostButton"),true);
        var card=new Border{Child=form,Padding=new Thickness(18)};card.SetResourceReference(StyleProperty,"Card");
        Content=new ScrollViewer{Content=card,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        Loaded+=(_,_)=>{if(!configure&&!string.IsNullOrWhiteSpace(user.Text))load.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
    }
}
