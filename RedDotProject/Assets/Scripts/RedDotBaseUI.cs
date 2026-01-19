using AppBase.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum RedDotType
{
    Red,//红色
    Green,//绿色
    RedWarning,//红色感叹号
    GreenWarning,//绿色感叹号

}

public partial class RedDotBaseUI : UIView
{
    protected string TAG = "RedDotBaseUI";
    public string Path;
    public RedDotType RedDotType = RedDotType.Red;
    public bool DisplayNum = false;



    private Animator animator;

    public virtual void Awake()
    {


    }
    public void Init(string path = "")
    {
        if (!string.IsNullOrEmpty(path)) Path = path;
        Game.RedDotModule.AddListener(Path, RedDotCallback);
        gameObject.SetActive(Game.RedDotModule.GetValue(Path) > 0);
    }


    private void OnDestroy()
    {
        if (string.IsNullOrEmpty(Path))
        {
            Debugger.LogWarning(TAG, "RedDotBaseUI Path is null or empty");
            return;
        }
        Game.RedDotModule.RemoveListener(Path, RedDotCallback);

    }
    public virtual void Start()
    {
        //this.gameObject.SetActive(false);

    }



    /// <summary>
    /// 初始化红点类型
    /// </summary>
    /// <param name="type"></param>
    protected void Init(RedDotType type)
    {
        RedDotType = type;
        SetIcon();
        PlayAnimtor();
    }

    protected void SetIcon()
    {
        switch (RedDotType)
        {
            case RedDotType.Red:
                UICommonFun.SetImageSprite(DotIcon.Image, AAConst.sp_common_reddot_red);
                break;
            case RedDotType.Green:
                UICommonFun.SetImageSprite(DotIcon.Image, AAConst.sp_common_reddot_green);
                break;
            case RedDotType.RedWarning:
                UICommonFun.SetImageSprite(DotIcon.Image, AAConst.sp_common_reddot_gantanhao_red);
                DotNum.SetActive(false);
                break;
            case RedDotType.GreenWarning:
                UICommonFun.SetImageSprite(DotIcon.Image, AAConst.sp_common_reddot_gantanhao_green);
                DotNum.SetActive(false);

                break;
            default:
                break;
        }
    }


    private void PlayAnimtor()
    {
        if (animator == null)
        {
            animator = this.GetComponent<Animator>();
        }
        if (animator != null)
        {
            animator.Play("RedDot");
        }

    }


    /// <summary>
    /// 设置红点数字
    /// </summary>
    /// <param name="value"></param>
    protected void SetNum(int value)
    {
        if (RedDotType == RedDotType.Red)
        {
            if (!DotNum.gameObject.activeSelf)
            {
                DotNum.gameObject.SetActive(true);
            }
            UICommonFun.SetTextNokey(DotNum.TextMeshProUGUI, value.ToString());
        }
        if (RedDotType == RedDotType.Green)
        {
            if (!DotNum.gameObject.activeSelf)
            {
                DotNum.gameObject.SetActive(true);
            }
            UICommonFun.SetTextNokey(DotNum.TextMeshProUGUI, value.ToString());
        }
    }

    protected virtual void RedDotCallback(int num)
    {
        Debugger.Log(TAG, $"RedDotBaseUI RedDotCallback num={num}  path {Path}");
        if (DisplayNum)
            SetNum(num);
    }



}
