using System;
using System.Collections;
using System.Collections.Generic;
using System.Windows.Forms;
using UnityEngine;

public class SafeMessageBox : MonoBehaviour
{
    public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
    {
        try
        {
            return System.Windows.Forms.MessageBox.Show(text, caption, buttons, icon);
        }
        catch
        {
            return DialogResult.None;
        }
    }
}
