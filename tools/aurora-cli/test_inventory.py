import unittest
from inventory import rows
class InventoryTests(unittest.TestCase):
    def test_controls_events_and_bindings(self):
        s='<Button Click="Save_Click" />\n<CheckBox IsChecked="{Binding Enabled}" Checked="OnChecked" />'
        r=rows('x.xaml',s)
        self.assertEqual([x['kind'] for x in r],['control','control','event','event','binding'])
        self.assertEqual(r[-1]['values'],['IsChecked','Enabled'])
        self.assertEqual(r[-1]['line'],2)
    def test_empty(self):
        self.assertEqual(rows('x.xaml','<Grid />'),[])
    def test_command_binding(self):
        r=rows('x.xaml','<MenuItem Command="{Binding RemoveCommand}" />')
        self.assertEqual(len(r),3)
        self.assertEqual(r[-1]['values'],['Command','RemoveCommand'])
if __name__=='__main__': unittest.main()
