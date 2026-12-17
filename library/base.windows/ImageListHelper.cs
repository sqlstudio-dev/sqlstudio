/*
 * Copyright (c) 2026 dev4fun. All rights reserved.
 * Copyright (c) 2009, 2018, Oracle and/or its affiliates. All rights reserved.

 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License, version 2.0,
 * as published by the Free Software Foundation.
 *
 * This program is designed to work with certain software (including
 * but not limited to OpenSSL) that is licensed under separate terms, as
 * designated in a particular file or component or in included license
 * documentation.  The authors of MySQL hereby grant you an additional
 * permission to link the program and your derivative works with the
 * separately licensed software that they have either included with
 * the program or referenced in the documentation.
 * This program is distributed in the hope that it will be useful,  but
 * WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See
 * the GNU General Public License, version 2.0, for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program; if not, write to the Free Software Foundation, Inc.,
 * 51 Franklin St, Fifth Floor, Boston, MA 02110-1301 USA 
 */

using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;

namespace MySQL.Utilities
{
	public class ImageListHelper
	{
		public static void Add(string FileName, ImageList Imagelist)
		{
      using (Bitmap bitmap = new Bitmap(FileName))
      {
        if (bitmap.RawFormat.Guid == ImageFormat.Icon.Guid)
        {
          using (Icon icon = new Icon(FileName))
            Imagelist.Images.Add(icon);
        }
        else
          Add(bitmap, Imagelist);
      }
		}

		public static void RestoreImageInfo(ImageList Imagelist)
		{
      // Retained for native callers. Images.Add maintains the image metadata itself.
		}

		public static int Add(Bitmap Bitmap, ImageList ImageList)
		{
      // The public API keeps the native images and managed keys in sync. Keep the
      // caller's bitmap unchanged and preserve the original resize-to-list behavior.
      using (Bitmap scaled = new Bitmap(Bitmap, ImageList.ImageSize.Width, ImageList.ImageSize.Height))
      {
        ImageList.Images.Add(scaled);
        // Images.Add defers copying images until the native handle exists. Materialize
        // it before disposing our temporary bitmap, including on the very first Add.
        IntPtr handle = ImageList.Handle;
        return ImageList.Images.Count - 1;
      }
		}
	}

}
