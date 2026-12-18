using WebExpress.WebUI.Test.Fixture;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace WebExpress.WebUI.Test.WebControl
{
    /// <summary>
    /// Tests the quickbar control and the items it hosts.
    /// </summary>
    public class UnitTestControlQuickbar
    {
        /// <summary>
        /// Tests the id property of the quickfilter control.
        /// </summary>
        [Theory]
        [InlineData(null, @"<div class=""wx-webui-quickbar"" role=""group"" aria-label=""Filter""></div>")]
        [InlineData("id", @"<div id=""id"" class=""wx-webui-quickbar"" role=""group"" aria-label=""Filter""></div>")]
        public void Id(string id, string expected)
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(id)
            {
            };

            // act
            var html = control.Render(context, visualTree);

            // validation
            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests adding a button to the quickfilter control.
        /// </summary>
        [Fact]
        public void AddButton()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemButton(null));

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"<div class=""wx-webui-quickbar"" role=""group"" aria-label=""Filter""><button type=""button"" class=""wx-quickfilter-button""></button></div>";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests adding a button with an icon and a badge, whose visuals are
        /// emitted as data attributes the client picks up when rebuilding the
        /// chip.
        /// </summary>
        [Fact]
        public void AddButtonWithIconAndBadge()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemButton("status")
            {
                Text = _ => "Status",
                Icon = _ => new IconHome(),
                Badge = _ => "42",
                BadgeColor = _ => new PropertyColorBackgroundBadge(TypeColorBackgroundBadge.Danger),
                PrimaryAction = _ => new ActionFilter()
            });

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""status"" type=""button"" class=""wx-quickfilter-button"" data-icon=""wx-icon-light wx-icon-light-home"" data-badge=""42"" data-badge-color=""text-bg-danger"" data-wx-primary-action=""filter"">Status</button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests adding a button with a user-defined badge color, which is
        /// emitted as an inline style instead of a css class.
        /// </summary>
        [Fact]
        public void AddButtonWithUserBadgeColor()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemButton("status")
            {
                Text = _ => "Status",
                Badge = _ => "7",
                BadgeColor = _ => new PropertyColorBackgroundBadge("#7c3aed"),
                PrimaryAction = _ => new ActionFilter()
            });

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""status"" type=""button"" class=""wx-quickfilter-button"" data-badge=""7"" data-badge-style=""background:#7c3aed;color:#fff;"" data-wx-primary-action=""filter"">Status</button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests a button whose filter names a field and a value, the condition a control that
        /// holds its rows itself evaluates; a value without a field is not written.
        /// </summary>
        [Fact]
        public void AddButtonWithFilterCondition()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemButton("active")
            {
                Text = _ => "Active",
                PrimaryAction = _ => new ActionFilter() { Group = "state", Exclusive = true, Field = "state", Value = "Active" }
            },
            new ControlQuickfilterItemButton("loose")
            {
                Text = _ => "Loose",
                PrimaryAction = _ => new ActionFilter() { Value = "ignored" }
            });

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""active"" type=""button"" class=""wx-quickfilter-button"" data-wx-primary-action=""filter"" data-wx-primary-group=""state"" data-wx-primary-exclusive=""true"" data-wx-primary-field=""state"" data-wx-primary-value=""Active"">Active</button><button id=""loose"" type=""button"" class=""wx-quickfilter-button"" data-wx-primary-action=""filter"">Loose</button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
            Assert.Equal("state", new ActionFilter() { Field = "state", Value = "Active" }.ToJson()["field"]);
            Assert.Equal("Active", new ActionFilter() { Field = "state", Value = "Active" }.ToJson()["value"]);
            Assert.False(new ActionFilter() { Value = "ignored" }.ToJson().ContainsKey("value"));
        }

        /// <summary>
        /// Tests adding buttons with a background color: a system color is
        /// emitted as its button css class, a user-defined color as a raw css
        /// color value.
        /// </summary>
        [Fact]
        public void AddButtonWithBackgroundColor()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemButton("system")
            {
                Text = _ => "System",
                BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Success),
                PrimaryAction = _ => new ActionFilter()
            },
            new ControlQuickfilterItemButton("user")
            {
                Text = _ => "User",
                BackgroundColor = _ => new PropertyColorButton("#7c3aed"),
                PrimaryAction = _ => new ActionFilter()
            });

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""system"" type=""button"" class=""wx-quickfilter-button"" data-color=""btn-success"" data-wx-primary-action=""filter"">System</button><button id=""user"" type=""button"" class=""wx-quickfilter-button"" data-color-value=""#7c3aed"" data-wx-primary-action=""filter"">User</button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests adding the item that creates a new filter. It carries no filter
        /// action of its own, but the plus icon the client draws it with.
        /// </summary>
        [Fact]
        public void AddAddItem()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemAdd("add")
            {
                Text = _ => "New filter",
                Tooltip = _ => "Create a new filter",
                PrimaryAction = _ => new ActionModal("filtermodal")
            });

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""add"" type=""button"" class=""wx-quickfilter-add"" title=""Create a new filter"" data-text=""New filter"" data-icon=""wx-icon-light wx-icon-light-plus""*>New filter</button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that the item creating a new filter keeps an authored icon
        /// instead of the plus default.
        /// </summary>
        [Fact]
        public void AddAddItemWithIcon()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemAdd("add")
            {
                Icon = _ => new IconHome()
            });

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""add"" type=""button"" class=""wx-quickfilter-add"" data-icon=""wx-icon-light wx-icon-light-home""></button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that the add item can be pointed at the application editor
        /// instead of an authored action.
        /// </summary>
        [Fact]
        public void AddAddItemWithAction()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemAdd("add")
            {
                PrimaryAction = _ => new ActionModal("filtereditor")
            });

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""add"" type=""button"" class=""wx-quickfilter-add"" data-icon=""wx-icon-light wx-icon-light-plus"" data-wx-primary-action=""modal"" data-wx-primary-target=""#filtereditor""></button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that the edit action is emitted as a hidden prototype, which the
        /// client copies onto the options menu of every user-defined chip.
        /// </summary>
        [Fact]
        public void EditAction()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null)
            {
                EditAction = _ => new ActionModal("filtereditor")
            };

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<div class=""wx-quickfilter-edit-action"" style=""display:none"" data-wx-primary-action=""modal"" data-wx-primary-target=""#filtereditor""></div>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that a quickfilter without an edit action stays as it was, so a
        /// bar of application filters carries no prototype.
        /// </summary>
        [Fact]
        public void WithoutEditAction()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // validation
            var html = control.Render(context, visualTree);

            Assert.DoesNotContain("wx-quickfilter-edit-action", html.ToString());
        }

        /// <summary>
        /// Tests adding an avatar filter item to the quickfilter control.
        /// </summary>
        [Fact]
        public void AddAvatar()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemAvatar("u1")
            {
                Text = _ => "Grace",
                Initials = _ => "GT",
                Color = _ => "#1d4ed8",
                PrimaryAction = _ => new ActionFilter() { Group = "assignee" }
            });

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""u1"" type=""button"" class=""wx-quickfilter-avatar"" data-name=""Grace"" data-initials=""GT"" data-color=""#1d4ed8"" data-wx-primary-action=""filter"" data-wx-primary-group=""assignee"">Grace</button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests adding an option dropdown filter item to the quickfilter control.
        /// </summary>
        [Fact]
        public void AddDropdown()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemDropdown("d1")
            {
                Text = _ => "Sprint"
            }
                .Add(new ControlQuickfilterItemDropdownItem("o1")
                {
                    Text = _ => "Current",
                    PrimaryAction = _ => new ActionFilter() { Group = "sprint", Exclusive = true }
                }));

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<div id=""d1"" class=""wx-quickfilter-dropdown"" data-text=""Sprint""><button id=""o1"" type=""button"" class=""wx-quickfilter-dropdown-option"" data-text=""Current"" data-wx-primary-action=""filter"" data-wx-primary-group=""sprint"" data-wx-primary-exclusive=""true"">Current</button></div>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests adding a dropdown option carrying a badge, whose text and color
        /// are emitted as data attributes on the option.
        /// </summary>
        [Fact]
        public void AddDropdownItemWithBadge()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemDropdown("d1")
            {
                Text = _ => "Sprint"
            }
                .Add(new ControlQuickfilterItemDropdownItem("o1")
                {
                    Text = _ => "Current",
                    Badge = _ => "14",
                    BadgeColor = _ => new PropertyColorBackgroundBadge(TypeColorBackgroundBadge.Danger),
                    PrimaryAction = _ => new ActionFilter() { Group = "sprint", Exclusive = true }
                }));

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<button id=""o1"" type=""button"" class=""wx-quickfilter-dropdown-option"" data-text=""Current"" data-badge=""14"" data-badge-color=""text-bg-danger"" data-wx-primary-action=""filter"" data-wx-primary-group=""sprint"" data-wx-primary-exclusive=""true"">Current</button>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests adding a multi-select filter item to the quickfilter control.
        /// </summary>
        [Fact]
        public void AddMultiSelect()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickfilterItemMultiSelect("m1")
            {
                Text = _ => "Tags"
            }
                .Add(new ControlQuickfilterItemDropdownItem("o1")
                {
                    Text = _ => "Bug",
                    PrimaryAction = _ => new ActionFilter() { Group = "tags" }
                }));

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<div id=""m1"" class=""wx-quickfilter-multiselect"" data-text=""Tags""><button id=""o1"" type=""button"" class=""wx-quickfilter-dropdown-option"" data-text=""Bug"" data-wx-primary-action=""filter"" data-wx-primary-group=""tags"">Bug</button></div>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that a quicksort item carries each order with its field and starting direction,
        /// and that an option without a label falls back to its id.
        /// </summary>
        [Fact]
        public void AddQuicksort()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuicksortItem("sort") { Text = _ => "Sort" }
                .Add
                (
                    new ControlQuicksortOption("prio") { Text = _ => "Priority", Field = "priority", Direction = TypeSortDirection.Descending },
                    new ControlQuicksortOption("title")
                ));

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<div id=""sort"" class=""wx-quicksort"" data-text=""Sort""><button type=""button"" class=""wx-quicksort-option"" data-id=""prio"" data-field=""priority"" data-dir=""desc"">Priority</button><button type=""button"" class=""wx-quicksort-option"" data-id=""title"" data-dir=""asc"">title</button></div>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that a quickgroup item carries the field each grouping splits by.
        /// </summary>
        [Fact]
        public void AddQuickgroup()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickgroupItem("group")
                .Add(new ControlQuickgroupOption("owner") { Text = _ => "Assignee", Field = "assignee", Icon = _ => new IconUser() }));

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<div id=""group"" class=""wx-quickgroup""><button type=""button"" class=""wx-quickgroup-option"" data-id=""owner"" data-icon=""*user"" data-field=""assignee"">Assignee</button></div>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that a quickhierarchy item carries the field that holds the parent, which is
        /// all the view needs to build its tree.
        /// </summary>
        [Fact]
        public void AddQuickhierarchy()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickhierarchyItem("tree")
                .Add(new ControlQuickhierarchyOption("deps") { Text = _ => "Dependencies", ParentField = "blockedBy" }));

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<div id=""tree"" class=""wx-quickhierarchy""><button type=""button"" class=""wx-quickhierarchy-option"" data-id=""deps"" data-parent=""blockedBy"">Dependencies</button></div>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that an arrange item carries its default, its switch, its search and favorites, the
        /// sections of its options and the prototypes of the actions that create, edit and manage
        /// options, which the client copies onto its menu entries.
        /// </summary>
        [Fact]
        public void QuickhierarchyActions()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);
            var control = new ControlQuickbar(null);

            // act
            control.Add(new ControlQuickhierarchyItem("tree")
            {
                Default = _ => "deps",
                Toggle = _ => true,
                Searchable = _ => true,
                AllowFavorites = _ => true,
                AddAction = _ => new ActionModal("pathadd"),
                EditAction = _ => new ActionModal("pathedit"),
                ManageAction = _ => new ActionModal("pathmanage")
            }
                .Add(new ControlQuickhierarchyOption("deps") { Text = _ => "Dependencies", ParentField = "blockedBy", Section = _ => "Built-in" }));

            // validation
            var html = control.Render(context, visualTree);
            var expected = @"*<div id=""tree"" class=""wx-quickhierarchy"" data-default=""deps"" data-toggle=""true"" data-searchable=""true"" data-allow-favorites=""true""><button type=""button"" class=""wx-quickhierarchy-option"" data-id=""deps"" data-section=""Built-in"" data-parent=""blockedBy"">Dependencies</button><div class=""wx-quickbar-arrange-add"" style=""display:none"" data-wx-primary-action=""modal"" data-wx-primary-target=""#pathadd""></div><div class=""wx-quickbar-arrange-edit"" style=""display:none"" data-wx-primary-action=""modal"" data-wx-primary-target=""#pathedit""></div><div class=""wx-quickbar-arrange-manage"" style=""display:none"" data-wx-primary-action=""modal"" data-wx-primary-target=""#pathmanage""></div></div>*";

            AssertExtensions.EqualWithPlaceholders(expected, html);
        }

        /// <summary>
        /// Tests that the arrange actions name their facet and option, so an ordinary button can
        /// drive the arrangement of its scope.
        /// </summary>
        [Fact]
        public void ArrangeActions()
        {
            // arrange
            var componentHub = UnitTestControlFixture.CreateAndRegisterComponentHubMock();
            var context = UnitTestControlFixture.CreateRenderContextMock();
            var visualTree = new VisualTreeControl(componentHub, context.PageContext);

            // act
            var sort = new ControlButton() { PrimaryAction = _ => new ActionSort { Option = "prio", Direction = TypeSortDirection.Descending } }.Render(context, visualTree).ToString();
            var group = new ControlButton() { PrimaryAction = _ => new ActionGroup { Option = "owner" } }.Render(context, visualTree).ToString();
            var hierarchy = new ActionHierarchy { Option = "deps" }.ToJson();

            // validation
            Assert.Contains(@"data-wx-primary-action=""sort"" data-wx-primary-option=""prio"" data-wx-primary-dir=""desc""", sort);
            Assert.Contains(@"data-wx-primary-action=""group"" data-wx-primary-option=""owner""", group);
            Assert.DoesNotContain("data-wx-primary-dir", group);
            Assert.Equal("hierarchy", hierarchy["action"]);
            Assert.Equal("deps", hierarchy["option"]);
        }
    }
}
