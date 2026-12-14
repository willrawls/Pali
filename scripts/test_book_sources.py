import unittest
from scripts.book_sources import collect, english_only, ep_book, human_book, pack
from collections import defaultdict

class BookSourcesTests(unittest.TestCase):
 def test_extract_keeps_all_english_and_removes_pali(self):
  original='> An English description.\n## Table of Contents\n# A heading\n> **Pāli original**\nA complete English sentence.\n> another Pali line\nSecond English sentence.\n'
  self.assertEqual(english_only(original),'> An English description.\n## Table of Contents\n# A heading\nA complete English sentence.\nSecond English sentence.\n')
 def test_unknown_format_fails_without_silent_loss(self):
  with self.assertRaises(ValueError):english_only('An unexpected new layout')
 def test_corresponding_translations_share_books(self):
  self.assertEqual(ep_book('en/md/Mūla/Sutta Piṭaka/Majjhima Nikāya/Majjhima_Nikāya/MN1.md'),human_book('mn118 | sujato'))
  self.assertEqual(ep_book('en/md/Mūla/Vinaya Piṭaka/Vinaya_Piṭaka/Mahāvaggapāḷi.md'),human_book('pli-tv-kd1 | brahmali'))
 def test_pack_never_truncates_or_loses_a_document(self):
  docs=[('one','first body'),('two','second body')]
  parts=pack(docs,len,50)
  self.assertEqual([(r,b) for part in parts for r,b,_ in part],docs)
  self.assertEqual(len(parts),2)
 def test_oversized_source_fails_instead_of_truncating(self):
  with self.assertRaises(ValueError):pack([('one','A'*100)],len,50)
 def test_parallel_material_is_labeled(self):
  groups=defaultdict(list);collect(groups,[('ma1 | patton','English parallel')],False)
  self.assertIn('COMPARATIVE NON-PALI',groups['11_MajjhimaNikaya'][0][0])

if __name__=='__main__':unittest.main()
