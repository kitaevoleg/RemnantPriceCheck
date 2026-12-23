using System;

namespace RemnantPriceCheck.Pricing;

public static class DamerauLevenshtein
{
	public static int Bounded(string a, string b, int maxEdits)
	{
		if (Math.Abs(a.Length - b.Length) > maxEdits)
		{
			return -1;
		}
		int length = a.Length;
		int length2 = b.Length;
		int[] array = new int[length2 + 1];
		int[] array2 = new int[length2 + 1];
		int[] array3 = new int[length2 + 1];
		for (int i = 0; i <= length2; i++)
		{
			array2[i] = i;
		}
		for (int j = 1; j <= length; j++)
		{
			array3[0] = j;
			int num = array3[0];
			for (int k = 1; k <= length2; k++)
			{
				int num2 = ((a[j - 1] != b[k - 1]) ? 1 : 0);
				int num3 = Math.Min(Math.Min(array3[k - 1] + 1, array2[k] + 1), array2[k - 1] + num2);
				if (j > 1 && k > 1 && a[j - 1] == b[k - 2] && a[j - 2] == b[k - 1])
				{
					num3 = Math.Min(num3, array[k - 2] + 1);
				}
				array3[k] = num3;
				if (num3 < num)
				{
					num = num3;
				}
			}
			if (num > maxEdits)
			{
				return -1;
			}
			int[] array4 = array2;
			int[] array5 = array3;
			array3 = array;
			array2 = array5;
			array = array4;
		}
		if (array2[length2] > maxEdits)
		{
			return -1;
		}
		return array2[length2];
	}
}
