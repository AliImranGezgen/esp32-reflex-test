/* Pilot Reflex Challenge - flat two-piece enclosure, mm.
   x: left to right, y: LCD end to USB end (as viewed on the PCB).
   All feature coordinates below are relative to the top-left PCB corner.
   'part' can be base, lid, fit_test or assembly. Lid is flipped for printing.
   Photo-estimated coordinates are NOT measured. Print fit_test first.
*/
part = "assembly"; // [base,lid,fit_test,assembly]
$fn = 48;

// User-supplied PCB dimensions and clearance under PCB.
board_w = 100;
board_l = 150;
under_clear = 7.5;
lcd_height = 15;
button_body = 10;
led_gap = 12; // assumed edge-to-edge; see pitch below

// Unmeasured dimensions / printing tolerances.
board_t = 1.6;
board_gap = 0.5;
wall = 4;
floor_t = 2.5;
roof_t = 2.4;
above_lcd = 2.5;
join_h = 3.4;
join_inset = 1.4;
join_clear = 0.25;
side_screws = true; // optional M2 x 4 mm, verify fit
side_pilot = 1.6;
side_clearance = 2.2;
led_d = 5;
led_pitch = led_gap + led_d; // change to 12 if centre-to-centre, or measure
led_middle = [48, 64];
led_open_w = 13;
led_open_l = 12;
// Photo-based estimates. Adjust after physical fit test.
lcd_center = [46, 27];
lcd_open = [78, 30]; // covers LCD bezel, not just active screen
button_center = [84, 88];
button_open = 26; // finger access to recessed tactile button
usb_x = 17;
usb_w = 18;
usb_below_board = 2;
usb_above_board = 12;
// Two visible diagonal mounting holes, estimated positions.
mount_centers = [[3,3],[97,147]];
mount_d = 6;
mount_pilot = 1.7; // M2 self-tapping screw pilot; check actual screw
mount_pilot_depth = 5;
// Extra supports at the remaining corners. Move if solder/wires conflict.
extra_supports = [[97,3],[3,147]];
support_d = 5;

origin = wall + board_gap;
W = board_w + 2*origin;
L = board_l + 2*origin;
base_h = floor_t + under_clear;
roof_z = join_h + board_t + lcd_height + above_lcd;
cover_h = roof_z;
eps = 0.03;

module rect(inset,z,h){
    translate([inset,inset,z]) cube([W-2*inset,L-2*inset,h]);
}
module corner_support(c,d){
    translate([origin+c[0],origin+c[1],floor_t-eps])
        cylinder(d=d,h=under_clear+eps);
}
module base(){
    difference(){
        union(){
            difference(){
                union(){
                    rect(0,0,base_h-join_h);
                    rect(join_inset,base_h-join_h-eps,join_h+eps);
                }
                rect(wall,floor_t,base_h-floor_t+eps);
            }
            for(c=mount_centers) corner_support(c,mount_d);
            for(c=extra_supports) corner_support(c,support_d);
        }
        // Pilot holes from top, blind; avoid penetrating the floor.
        for(c=mount_centers)
            translate([origin+c[0],origin+c[1],base_h-mount_pilot_depth])
                cylinder(d=mount_pilot,h=mount_pilot_depth+eps);
        // Optional side-screw pilot holes, below PCB plane.
        if(side_screws){
            translate([join_inset-eps,L/2,base_h-join_h/2])
                rotate([0,90,0]) cylinder(d=side_pilot,h=2.2);
            translate([W-join_inset+eps,L/2,base_h-join_h/2])
                rotate([0,-90,0]) cylinder(d=side_pilot,h=2.2);
        }
        // Open notch at USB end.
        translate([origin+usb_x-usb_w/2,L-wall-eps,base_h-usb_below_board])
            cube([usb_w,wall+2*eps,usb_below_board+eps]);
    }
}
module aperture_2d(){
    translate([origin+lcd_center[0],origin+lcd_center[1]])
        square(lcd_open,center=true);
    for(i=[-2:2])
        translate([origin+led_middle[0]+i*led_pitch,origin+led_middle[1]])
            scale([led_open_w/2,led_open_l/2]) circle(r=1);
    translate([origin+button_center[0],origin+button_center[1]])
        circle(d=button_open);
}
module lid(){
    difference(){
        rect(0,0,cover_h);
        // Bottom joining skirt overlaps the base lip.
        rect(join_inset-join_clear,-eps,join_h+eps*2);
        // Main internal cavity, above joining skirt.
        rect(wall,join_h,cover_h-join_h-roof_t);
        // Optional matching clearance holes in the skirt.
        if(side_screws){
            translate([-eps,L/2,join_h/2])
                rotate([0,90,0]) cylinder(d=side_clearance,h=join_inset+eps);
            translate([W+eps,L/2,join_h/2])
                rotate([0,-90,0]) cylinder(d=side_clearance,h=join_inset+eps);
        }
        // LCD, 5 LEDs and finger opening.
        translate([0,0,cover_h-roof_t-eps])
            linear_extrude(height=roof_t+2*eps) aperture_2d();
        // USB cable connector clearance, aligned with base notch.
        translate([origin+usb_x-usb_w/2,L-wall-eps,-eps])
            cube([usb_w,wall+2*eps,join_h+board_t+usb_above_board+eps]);
    }
}
module fit_test(){
    // 1.2 mm full-size sheet; align outer edges of sheet to PCB edges.
    // Hold parallel above board: this is a position test, NOT a height test.
    difference(){
        cube([board_w,board_l,1.2]);
        translate([-origin,-origin,-eps])
            linear_extrude(height=1.2+2*eps) aperture_2d();
        for(c=mount_centers)
            translate([c[0],c[1],-eps]) cylinder(d=3,h=1.2+2*eps);
    }
}
if(part=="base") base();
else if(part=="lid") translate([0,L,cover_h]) rotate([180,0,0]) lid();
else if(part=="fit_test") fit_test();
else {
    color("#424c59") base();
    color("#26354a",0.65) translate([0,0,base_h-join_h]) lid();
    %translate([origin,origin,base_h]) cube([board_w,board_l,board_t]);
}
